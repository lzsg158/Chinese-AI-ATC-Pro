#!/usr/bin/env python3
"""Local speech sidecar for Chinese AI ATC (Whisper STT / Kokoro or Piper TTS).

Standard library only for the HTTP layer; the engines are imported lazily so the
server still starts (and reports availability) when a model stack is missing.
The process binds 127.0.0.1 only: it is a local helper, never a public service.

Run:
    python tools/speech-sidecar/sidecar.py --port 8765

Endpoints:
    GET  /health                       engine availability
    POST /stt?sample_rate=16000&language=zh&prompt=...
         body: raw PCM s16le mono       -> {"text": "...", "engine": "faster-whisper"}
    POST /tts  {"text": "...", "voice": "...", "speed": 1.0, "language": "zh", "engine": "auto"}
         -> audio/wav (16-bit PCM) with X-Sidecar-Engine header

Environment:
    SIDECAR_STT_MODEL          faster-whisper model name (default "small")
    SIDECAR_STT_DEVICE         cpu | cuda (default "cpu")
    SIDECAR_STT_COMPUTE_TYPE   int8 | float16 ... (default "int8")
    SIDECAR_KOKORO_MODEL       path to kokoro-*.onnx
    SIDECAR_KOKORO_VOICES      path to voices-*.bin
    SIDECAR_KOKORO_VOICE       default kokoro voice (default "zf_xiaobei")
    SIDECAR_PIPER_BIN          piper executable (default "piper")
    SIDECAR_PIPER_MODEL        path to a .onnx piper voice
"""
from __future__ import annotations

import argparse
import importlib.util
import io
import json
import os
import shutil
import subprocess
import sys
import tempfile
import threading
import wave
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

MAX_STT_BYTES = 64 * 1024 * 1024
MAX_TTS_CHARS = 4000

_stt_lock = threading.Lock()
_stt_model = None
_kokoro_lock = threading.Lock()
_kokoro_model = None


def _env(name: str, default: str) -> str:
    value = os.environ.get(name, "").strip()
    return value or default


def _stt_available() -> tuple[bool, str | None]:
    if importlib.util.find_spec("faster_whisper") is None:
        return False, "faster_whisper is not installed"
    if importlib.util.find_spec("numpy") is None:
        return False, "numpy is not installed"
    return True, None


def _kokoro_paths() -> tuple[str, str]:
    base = os.path.dirname(os.path.abspath(__file__))
    model = _env("SIDECAR_KOKORO_MODEL", os.path.join(base, "models", "kokoro-v1.0.onnx"))
    voices = _env("SIDECAR_KOKORO_VOICES", os.path.join(base, "models", "voices-v1.0.bin"))
    return model, voices


def _kokoro_available() -> tuple[bool, str | None]:
    if importlib.util.find_spec("kokoro_onnx") is None:
        return False, "kokoro_onnx is not installed"
    model, voices = _kokoro_paths()
    if not os.path.isfile(model):
        return False, f"kokoro model not found: {model}"
    if not os.path.isfile(voices):
        return False, f"kokoro voices not found: {voices}"
    return True, None


def _piper_paths() -> tuple[str, str]:
    binary = _env("SIDECAR_PIPER_BIN", "piper")
    model = _env("SIDECAR_PIPER_MODEL", os.path.join(os.path.dirname(os.path.abspath(__file__)), "models", "zh_CN-huayan-medium.onnx"))
    return binary, model


def _piper_available() -> tuple[bool, str | None]:
    binary, model = _piper_paths()
    resolved = binary if os.path.isfile(binary) else shutil.which(binary)
    if not resolved:
        return False, f"piper executable not found: {binary}"
    if not os.path.isfile(model):
        return False, f"piper model not found: {model}"
    return True, None


def _load_stt():
    global _stt_model
    with _stt_lock:
        if _stt_model is None:
            from faster_whisper import WhisperModel  # imported lazily
            _stt_model = WhisperModel(
                _env("SIDECAR_STT_MODEL", "small"),
                device=_env("SIDECAR_STT_DEVICE", "cpu"),
                compute_type=_env("SIDECAR_STT_COMPUTE_TYPE", "int8"),
            )
        return _stt_model


def _load_kokoro():
    global _kokoro_model
    with _kokoro_lock:
        if _kokoro_model is None:
            from kokoro_onnx import Kokoro  # imported lazily
            model, voices = _kokoro_paths()
            _kokoro_model = Kokoro(model, voices)
        return _kokoro_model


def _wav_bytes(pcm16: bytes, sample_rate: int) -> bytes:
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(sample_rate)
        handle.writeframes(pcm16)
    return buffer.getvalue()


def _recognize(pcm: bytes, sample_rate: int, language: str, prompt: str) -> str:
    import numpy as np
    model = _load_stt()
    audio = np.frombuffer(pcm, dtype=np.int16).astype(np.float32) / 32768.0
    if sample_rate != 16000 and len(audio) > 0:
        # Linear resample; Whisper expects 16 kHz. Callers normally already send 16 kHz.
        target = int(len(audio) * 16000 / sample_rate)
        if target > 0:
            audio = np.interp(np.linspace(0, len(audio) - 1, target), np.arange(len(audio)), audio).astype(np.float32)
    segments, _info = model.transcribe(
        audio,
        language=language or None,
        initial_prompt=prompt or None,
        vad_filter=False,
        beam_size=1,
    )
    return "".join(segment.text for segment in segments).strip()


def _synthesize_kokoro(text: str, voice: str, speed: float, language: str) -> bytes:
    import numpy as np
    model = _load_kokoro()
    chosen = voice or _env("SIDECAR_KOKORO_VOICE", "zf_xiaobei")
    lang = language or ("zh" if chosen.startswith("z") else "en-us")
    samples, sample_rate = model.create(text, voice=chosen, speed=float(speed or 1.0), lang=lang)
    pcm = np.clip(np.asarray(samples, dtype=np.float32) * 32767.0, -32768, 32767).astype(np.int16)
    return _wav_bytes(pcm.tobytes(), int(sample_rate))


def _synthesize_piper(text: str, language: str) -> bytes:
    binary, model = _piper_paths()
    resolved = binary if os.path.isfile(binary) else shutil.which(binary)
    if not resolved:
        raise RuntimeError("piper executable not found")
    temp_path = tempfile.mktemp(suffix=".wav")
    try:
        completed = subprocess.run(
            [resolved, "--model", model, "--output_file", temp_path],
            input=text.encode("utf-8"),
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            timeout=120,
        )
        if completed.returncode != 0:
            raise RuntimeError("piper synthesis failed")
        with open(temp_path, "rb") as handle:
            return handle.read()
    finally:
        try:
            os.remove(temp_path)
        except OSError:
            pass


class Handler(BaseHTTPRequestHandler):
    server_version = "ChineseAiAtcSpeechSidecar/1.0"

    def log_message(self, fmt, *args):  # keep console quiet; errors still surface as HTTP codes
        return

    def _send_json(self, status: int, payload: dict) -> None:
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def _send_bytes(self, status: int, body: bytes, content_type: str, headers: dict | None = None) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        for key, value in (headers or {}).items():
            self.send_header(key, value)
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        url = urlparse(self.path)
        if url.path != "/health":
            self._send_json(404, {"error": "not_found"})
            return
        stt_ok, stt_reason = _stt_available()
        kokoro_ok, kokoro_reason = _kokoro_available()
        piper_ok, piper_reason = _piper_available()
        self._send_json(200, {
            "status": "ok",
            "service": "chinese-ai-atc-speech-sidecar",
            "stt": {"engine": "faster-whisper", "model": _env("SIDECAR_STT_MODEL", "small"), "available": stt_ok, "reason": stt_reason},
            "tts": {
                "engines": [
                    {"name": "kokoro", "available": kokoro_ok, "reason": kokoro_reason},
                    {"name": "piper", "available": piper_ok, "reason": piper_reason},
                ],
                "default": "kokoro" if kokoro_ok else ("piper" if piper_ok else None),
            },
        })

    def do_POST(self):
        url = urlparse(self.path)
        if url.path == "/stt":
            self._handle_stt(url)
        elif url.path == "/tts":
            self._handle_tts()
        else:
            self._send_json(404, {"error": "not_found"})

    def _read_body(self, limit: int) -> bytes | None:
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = 0
        if length <= 0 or length > limit:
            self._send_json(400, {"error": "invalid_body"})
            return None
        data = self.rfile.read(length)
        if len(data) != length:
            self._send_json(400, {"error": "truncated_body"})
            return None
        return data

    def _handle_stt(self, url):
        ok, _reason = _stt_available()
        if not ok:
            self._send_json(503, {"error": "stt_unavailable"})
            return
        body = self._read_body(MAX_STT_BYTES)
        if body is None:
            return
        query = parse_qs(url.query)
        try:
            sample_rate = int(query.get("sample_rate", ["16000"])[0])
        except ValueError:
            sample_rate = 16000
        language = query.get("language", [""])[0]
        prompt = query.get("prompt", [""])[0][:1000]
        try:
            text = _recognize(body, sample_rate, language, prompt)
        except Exception:
            self._send_json(500, {"error": "stt_failed"})
            return
        self._send_json(200, {"text": text, "engine": "faster-whisper"})

    def _handle_tts(self):
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = 0
        if length <= 0 or length > 256 * 1024:
            self._send_json(400, {"error": "invalid_body"})
            return
        try:
            payload = json.loads(self.rfile.read(length).decode("utf-8"))
        except Exception:
            self._send_json(400, {"error": "invalid_json"})
            return
        text = str(payload.get("text", "")).strip()
        if not text or len(text) > MAX_TTS_CHARS:
            self._send_json(400, {"error": "invalid_text"})
            return
        engine = str(payload.get("engine", "auto") or "auto").lower()
        voice = str(payload.get("voice", "") or "")
        language = str(payload.get("language", "") or "")
        try:
            speed = float(payload.get("speed", 1.0) or 1.0)
        except (TypeError, ValueError):
            speed = 1.0
        kokoro_ok, _ = _kokoro_available()
        piper_ok, _ = _piper_available()
        order: list[str]
        if engine == "kokoro":
            order = ["kokoro"]
        elif engine == "piper":
            order = ["piper"]
        else:
            order = [name for name, avail in (("kokoro", kokoro_ok), ("piper", piper_ok)) if avail]
        if not order:
            self._send_json(503, {"error": "tts_unavailable"})
            return
        wav = None
        used = ""
        for name in order:
            try:
                if name == "kokoro":
                    wav = _synthesize_kokoro(text, voice, speed, language)
                else:
                    wav = _synthesize_piper(text, language)
                used = name
                break
            except Exception:
                continue
        if wav is None:
            self._send_json(500, {"error": "tts_failed"})
            return
        self._send_bytes(200, wav, "audio/wav", {"X-Sidecar-Engine": used})


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Local speech sidecar for Chinese AI ATC")
    parser.add_argument("--host", default="127.0.0.1", help="bind address (loopback only)")
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--reload", action="store_true", help="always reload models on each request")
    args = parser.parse_args(argv)
    if args.host not in ("127.0.0.1", "::1", "localhost"):
        print("Refusing to bind outside loopback.", file=sys.stderr)
        return 2
    server = ThreadingHTTPServer((args.host, args.port), Handler)
    print(f"speech sidecar listening on http://{args.host}:{args.port}", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

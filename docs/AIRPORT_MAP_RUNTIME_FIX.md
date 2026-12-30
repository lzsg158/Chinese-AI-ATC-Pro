# Airport map runtime repair — 2026-12-30

User evidence on 0.1.159: main dashboard identified ZSSS from runtime Bridge
facility data; opening the airport map caused the application to exit and
no map was displayed. This is not a missing airport-ledger problem.

## Findings and changes

- AirportMapWindow XAML checks its layers before the named canvases exist.
  Guard initialization and closure before any redraw; use a self-contained
  product theme; catch map construction and drawing failures at the map
  boundary instead of allowing the entire Host to exit.
- Native bridge.cpp emits a connection/connected line before the
  --airport-facility response. Map parsing previously rejected that message
  type. Accept the native acknowledgement while retaining terminal, identity
  and declared-count checks, distinguishing no drawable geometry.
- Pass the exact resolved Bridge executable from the live connection into
  the map geometry service, not a second discovery of a potentially older
  executable. Preserve the current airport identity even when geometry
  fails, wait for identity automatically and reject stale airport results.
- Regression tests cover native-format synthetic facility rows, complete
  layer geometry and failed/incomplete/wrong-identity results, plus actual
  Windows WPF construction, map drawing, layer toggles and error display.
  No simulator scan, manual ledger import or production airport data added.

## Acceptance

CI must pass Linux and Windows, including the real WPF tests, before a
release. Live acceptance still requires opening the map in MSFS 2024 and
seeing the current airport's available geometry and fresh ownship position.
No claim of all-airport coverage, apron geometry (not provided by this
facility query), or separate 3D-map acceptance. PC-01 runtime identity
and the online-update implementation are not changed.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 英文管制通话的本地确定性意图解析（移植自 StormATC DeterministicPilotIntentParser，MIT）。
/// 不联网、不做管制判定；呼号与待复诵上下文由调用方注入。
/// </summary>
public sealed class EnglishPilotIntentParser
{
    private static readonly (EnglishPilotIntentType Type, double Confidence, string[] Phrases)[] Rules =
    [
        (EnglishPilotIntentType.Mayday, 0.99, ["mayday"]),
        (EnglishPilotIntentType.PanPan, 0.99, ["panpan", "pan pan"]),
        (EnglishPilotIntentType.GoAround, 0.97, ["going around", "go around", "going missed", "missed approach"]),
        (EnglishPilotIntentType.SayAgain, 0.95, ["say again", "repeat that", "repeat please"]),
        (EnglishPilotIntentType.Unable, 0.95, ["unable"]),
        (EnglishPilotIntentType.Correction, 0.9, ["correction"]),
        (EnglishPilotIntentType.RadioCheck, 0.95, ["radio check", "how do you read", "read you"]),
        (EnglishPilotIntentType.RequestFrequency, 0.96,
            ["what s the frequency", "what is the frequency", "which frequency",
             "frequency please", "ground frequency", "tower frequency",
             "departure frequency please", "approach frequency please"]),
        (EnglishPilotIntentType.RequestIfrClearance, 0.96,
            ["request ifr clearance", "request clearance", "ifr clearance", "ready to copy",
             "request ifr", "clearance request"]),
        (EnglishPilotIntentType.RequestPushback, 0.96,
            ["request pushback", "ready for pushback", "request push", "ready for push", "pushback request"]),
        (EnglishPilotIntentType.RequestTaxiToStand, 0.94,
            ["taxi to stand", "taxi to gate", "request stand", "request gate", "taxi to the stand"]),
        (EnglishPilotIntentType.RequestProgressiveTaxi, 0.97,
            ["request progressive taxi", "progressive taxi", "progressive instructions",
             "unsure of the taxi route", "lost while taxiing", "where do i taxi"]),
        (EnglishPilotIntentType.RequestTaxi, 0.95,
            ["request taxi", "ready for taxi", "ready to taxi", "taxi request"]),
        (EnglishPilotIntentType.ReportHoldingShort, 0.95,
            ["holding short", "hold short of", "at the holding point", "holding point"]),
        (EnglishPilotIntentType.ReadyForDeparture, 0.95,
            ["ready for departure", "ready for takeoff", "ready to depart", "ready for the roll"]),
        (EnglishPilotIntentType.ReportRunwayVacated, 0.94,
            ["runway vacated", "vacated the runway", "clear of the runway", "runway is clear"]),
        (EnglishPilotIntentType.ReportAirborne, 0.9, ["airborne", "we are off", "off the ground"]),
        (EnglishPilotIntentType.ReportEstablished, 0.95,
            ["established", "established on the", "localizer established", "on the localizer"]),
        (EnglishPilotIntentType.RequestApproach, 0.93,
            ["request approach", "request the ils", "request vectors for", "request the approach"]),
        (EnglishPilotIntentType.RequestDirect, 0.93, ["request direct", "direct to", "can we go direct"]),
        (EnglishPilotIntentType.RequestDeviation, 0.92,
            ["request deviation", "deviate", "request weather deviation", "deviation for weather"]),
        (EnglishPilotIntentType.RequestClimb, 0.92, ["request climb", "request higher", "requesting climb"]),
        (EnglishPilotIntentType.RequestDescent, 0.92, ["request descent", "request lower", "requesting descent"]),
        (EnglishPilotIntentType.CheckIn, 0.88,
            ["checking in", "with you", "good day", "passing", "climbing through"]),
        // 具体复诵先于通用 "cleared to"/"squawk"，避免 "cleared to land" 被读成放行复诵。
        (EnglishPilotIntentType.TakeoffReadback, 0.8, ["cleared for takeoff", "cleared for take off"]),
        (EnglishPilotIntentType.LandingReadback, 0.8, ["cleared to land"]),
        (EnglishPilotIntentType.ClearanceReadback, 0.75, ["cleared to", "squawk"]),
        (EnglishPilotIntentType.TaxiReadback, 0.7, ["taxi via", "via alpha", "via bravo", "via charlie"]),
        (EnglishPilotIntentType.AltitudeReadback, 0.65, ["climbing", "descending", "maintaining", "leaving"]),
        (EnglishPilotIntentType.HeadingReadback, 0.7, ["heading"]),
        (EnglishPilotIntentType.FrequencyReadback, 0.7, ["contact", "over to", "switching to"]),
        (EnglishPilotIntentType.InitialCall, 0.6, ["good morning", "good afternoon", "good evening", "hello"]),
    ];

    private static readonly string[] DirectionWords =
        ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    public string ParserName => "Deterministic";

    public EnglishPilotIntentResult Parse(
        string? transcript,
        string? sessionCallsign = null,
        PendingReadbackContext? pending = null)
    {
        string original = transcript ?? string.Empty;
        string normalized = Normalize(original);

        if (normalized.Length == 0)
        {
            return new EnglishPilotIntentResult
            {
                Type = EnglishPilotIntentType.Unknown,
                SourceTranscript = original,
                RequiresClarification = true,
                ClarificationReason = "Empty transmission.",
            };
        }

        EnglishPilotIntentEntities entities = ExtractEntities(normalized);
        (EnglishPilotIntentType type, double confidence) = MatchRule(normalized);
        (type, confidence) = RefineWithPendingReadback(
            pending, type, confidence, entities, normalized, sessionCallsign);

        string? callsign = null;
        if (!string.IsNullOrWhiteSpace(sessionCallsign))
        {
            string compact = normalized.Replace(" ", string.Empty);
            string expected = sessionCallsign.Trim().Replace(" ", string.Empty).ToLowerInvariant();
            if (compact.Contains(expected, StringComparison.Ordinal))
            {
                callsign = sessionCallsign.Trim().ToUpperInvariant();
                confidence = Math.Min(1.0, confidence + 0.04);
            }
            else
            {
                confidence = Math.Max(0.0, confidence - 0.10);
            }
        }

        if (type == EnglishPilotIntentType.Unknown)
        {
            return new EnglishPilotIntentResult
            {
                Type = type,
                Confidence = 0,
                Callsign = callsign,
                Entities = entities,
                SourceTranscript = original,
                RequiresClarification = true,
                ClarificationReason = "No known phraseology pattern matched.",
            };
        }

        return new EnglishPilotIntentResult
        {
            Type = type,
            Confidence = Math.Round(confidence, 3),
            Callsign = callsign,
            Entities = entities,
            ReadbackItems = BuildReadbackItems(entities),
            SourceTranscript = original,
        };
    }

    private static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c) || c == '.')
            {
                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(' ');
            }
        }

        return Spaces.Replace(builder.ToString(), " ").Trim();
    }

    private static (EnglishPilotIntentType Type, double Confidence) MatchRule(string transcript)
    {
        if (IsBriefAcknowledgement(transcript))
        {
            return (EnglishPilotIntentType.PilotAcknowledgement, 0.95);
        }

        foreach (var rule in Rules)
        {
            foreach (string phrase in rule.Phrases)
            {
                if (ContainsPhrase(transcript, phrase))
                {
                    return (rule.Type, rule.Confidence);
                }
            }
        }

        return (EnglishPilotIntentType.Unknown, 0);
    }

    private static bool IsBriefAcknowledgement(string transcript)
    {
        string[] tokens = transcript.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 6)
        {
            return false;
        }

        return ContainsPhrase(transcript, "roger")
            || ContainsPhrase(transcript, "will comply")
            || ContainsPhrase(transcript, "thank you")
            || ContainsPhrase(transcript, "thanks")
            || ContainsPhrase(transcript, "got it");
    }

    private static bool ContainsPhrase(string transcript, string phrase) =>
        Regex.IsMatch(
            transcript,
            $@"(?<![a-z0-9]){Regex.Escape(phrase)}(?![a-z0-9])",
            RegexOptions.CultureInvariant);

    private static (EnglishPilotIntentType, double) RefineWithPendingReadback(
        PendingReadbackContext? pending,
        EnglishPilotIntentType type,
        double confidence,
        EnglishPilotIntentEntities entities,
        string transcript,
        string? sessionCallsign)
    {
        if (pending is null
            || pending.ExpectedReadbackType == EnglishPilotIntentType.Unknown
            || pending.ExpectedItemTypes.Count == 0)
        {
            return (type, confidence);
        }

        int matched = CountMatchingExpectedItems(pending, entities, transcript, sessionCallsign);
        if (matched == 0)
        {
            return (type, confidence);
        }

        double coverage = (double)matched / Math.Max(pending.ExpectedItemTypes.Count, 1);

        if (type == pending.ExpectedReadbackType)
        {
            return (type, Math.Min(1.0, confidence + coverage * 0.2));
        }

        bool contextCanResolve =
            type == EnglishPilotIntentType.Unknown
            || confidence < 0.8
            || (pending.ExpectedReadbackType == EnglishPilotIntentType.TaxiReadback
                && type == EnglishPilotIntentType.ReportHoldingShort);

        if (contextCanResolve && coverage >= 0.5)
        {
            return (pending.ExpectedReadbackType, Math.Min(0.95, 0.65 + coverage * 0.3));
        }

        return (type, confidence);
    }

    private static int CountMatchingExpectedItems(
        PendingReadbackContext pending,
        EnglishPilotIntentEntities entities,
        string transcript,
        string? sessionCallsign)
    {
        int matched = 0;
        foreach (string expected in pending.ExpectedItemTypes)
        {
            bool present = expected switch
            {
                "Runway" or "HoldShortRunway" => entities.Runway is not null,
                "InitialAltitude" or "CruiseAltitude" => entities.AltitudeFeet is not null,
                "Squawk" => entities.Squawk is not null,
                "Frequency" => entities.FrequencyMHz is not null,
                "Heading" => entities.HeadingDegrees is not null,
                "TaxiRoute" => entities.Taxiways.Count > 0,
                "Callsign" => !string.IsNullOrWhiteSpace(sessionCallsign)
                    && transcript.Replace(" ", string.Empty)
                        .Contains(sessionCallsign.Trim().Replace(" ", string.Empty).ToLowerInvariant(), StringComparison.Ordinal),
                _ => false,
            };

            if (present)
            {
                matched++;
            }
        }

        return matched;
    }

    private static EnglishPilotIntentEntities ExtractEntities(string transcript)
    {
        string? runway = ExtractRunway(transcript);
        bool mentionsHoldShort = ContainsPhrase(transcript, "hold short") || ContainsPhrase(transcript, "holding short");

        return new EnglishPilotIntentEntities
        {
            Runway = runway,
            AltitudeFeet = ExtractAltitude(transcript),
            Squawk = ExtractSquawk(transcript),
            FrequencyMHz = ExtractFrequency(transcript),
            HeadingDegrees = ExtractHeading(transcript),
            Taxiways = ExtractTaxiways(transcript),
            Waypoint = ExtractWaypoint(transcript),
            ApproachName = ExtractApproachName(transcript),
            Stand = ExtractStand(transcript),
            PushbackDirection = ExtractPushbackDirection(transcript),
            MentionsHoldShort = mentionsHoldShort,
            HoldShortRunway = mentionsHoldShort ? runway : null,
        };
    }

    private static string? ExtractRunway(string transcript)
    {
        int index = transcript.IndexOf("runway", StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        string scope = transcript[(index + "runway".Length)..];
        Match match = Regex.Match(scope, @"\b(\d{1,2})\s*(left|right|centre|center|l|r|c)?\b", RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            string? spoken = SpokenNumbers.ParseSpokenDigitRun(scope, expectedLength: 2)
                ?? SpokenNumbers.ParseSpokenDigitRun(scope, expectedLength: 1);
            if (spoken is null
                || !int.TryParse(spoken, NumberStyles.Integer, CultureInfo.InvariantCulture, out int spokenNumber)
                || spokenNumber < 1 || spokenNumber > 36)
            {
                return null;
            }

            return spokenNumber.ToString("00", CultureInfo.InvariantCulture) + ExtractRunwaySide(scope);
        }

        if (!int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            || number < 1 || number > 36)
        {
            return null;
        }

        string? side = match.Groups[2].Success ? match.Groups[2].Value.ToLowerInvariant() : null;
        string suffix = side switch
        {
            "left" or "l" => "L",
            "right" or "r" => "R",
            "centre" or "center" or "c" => "C",
            _ => ExtractRunwaySide(scope),
        };
        return number.ToString("00", CultureInfo.InvariantCulture) + suffix;
    }

    private static string ExtractRunwaySide(string scope)
    {
        foreach (string keyword in new[] { "left", "right", "centre", "center" })
        {
            if (ContainsPhrase(scope, keyword))
            {
                return keyword switch
                {
                    "left" => "L",
                    "right" => "R",
                    _ => "C",
                };
            }
        }

        return string.Empty;
    }

    private static int? ExtractAltitude(string transcript)
    {
        Match match = Regex.Match(transcript, @"\bflight\s+level\s+(\d{2,3})\b", RegexOptions.CultureInvariant);
        if (match.Success)
        {
            return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 100;
        }

        match = Regex.Match(transcript, @"\b(\d{1,3})\s+(\d{3})\s*(?:feet|ft)\b", RegexOptions.CultureInvariant);
        if (match.Success)
        {
            return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 1000
                + int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        }

        match = Regex.Match(transcript, @"\b(\d{2,5})\s*(?:feet|ft)\b", RegexOptions.CultureInvariant);
        if (match.Success)
        {
            return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        match = Regex.Match(transcript, @"\b(\d{1,3})\s+thousand\b", RegexOptions.CultureInvariant);
        if (match.Success)
        {
            return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 1000;
        }

        // Spoken English numbers ("climb seven thousand"); only when the utterance carries a
        // scale/unit word, otherwise a bare squawk would be misread as an altitude.
        if (Regex.IsMatch(transcript, @"\b(feet|ft|thousand|hundred|flight\s+level)\b", RegexOptions.CultureInvariant))
        {
            return SpokenNumbers.ParseSpokenAltitude(transcript);
        }

        return null;
    }

    private static string? ExtractSquawk(string transcript)
    {
        Match match = Regex.Match(transcript, @"\bsquawk\s+((?:\d\s*){4})", RegexOptions.CultureInvariant);
        if (match.Success)
        {
            string digits = new(match.Groups[1].Value.Where(char.IsDigit).ToArray());
            return digits.Length == 4 ? digits : null;
        }

        int index = transcript.IndexOf("squawk", StringComparison.Ordinal);
        return index < 0
            ? null
            : SpokenNumbers.ParseSpokenDigitRun(transcript[(index + "squawk".Length)..], expectedLength: 4);
    }

    private static decimal? ExtractFrequency(string transcript)
    {
        Match match = Regex.Match(transcript, @"\b(\d{3})\.(\d{1,3})\b", RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            match = Regex.Match(transcript, @"\b(\d{3})\s+decimal\s+(\d{1,3})\b", RegexOptions.CultureInvariant);
        }

        if (!match.Success)
        {
            return SpokenNumbers.ParseSpokenFrequency(transcript);
        }

        return decimal.TryParse(
            match.Groups[1].Value + "." + match.Groups[2].Value,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out decimal value)
            ? value
            : null;
    }

    private static int? ExtractHeading(string transcript)
    {
        int index = transcript.IndexOf("heading", StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        string scope = transcript[(index + "heading".Length)..];
        Match match = Regex.Match(scope, @"\b(\d{1,3})\b", RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            string? spoken = SpokenNumbers.ParseSpokenDigitRun(scope);
            return spoken is not null
                && int.TryParse(spoken, NumberStyles.Integer, CultureInfo.InvariantCulture, out int spokenValue)
                ? spokenValue % 360
                : null;
        }

        return int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value % 360
            : null;
    }

    private static IReadOnlyList<string> ExtractTaxiways(string transcript)
    {
        int viaIndex = transcript.IndexOf(" via ", StringComparison.Ordinal);
        if (viaIndex < 0)
        {
            return Array.Empty<string>();
        }

        string scope = transcript[(viaIndex + 5)..];
        int stopIndex = scope.IndexOf(" hold ", StringComparison.Ordinal);
        if (stopIndex >= 0)
        {
            scope = scope[..stopIndex];
        }

        return PhoneticAlphabet.ExtractTaxiwayIdentifiers(scope);
    }

    private static string? ExtractWaypoint(string transcript)
    {
        int index = transcript.IndexOf("direct", StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        string remainder = transcript[(index + "direct".Length)..].Trim();
        if (remainder.StartsWith("to ", StringComparison.Ordinal))
        {
            remainder = remainder[3..].Trim();
        }

        string[] tokens = remainder.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return null;
        }

        string letters = ExtractPhoneticLetters(remainder);
        if (letters.Length >= 3)
        {
            return letters;
        }

        return tokens[0].ToUpperInvariant();
    }

    private static string ExtractPhoneticLetters(string text)
    {
        var builder = new StringBuilder();
        foreach (string token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (PhoneticAlphabet.TryGetLetter(token, out char letter))
            {
                builder.Append(letter);
            }
            else if (token.Length == 1 && char.IsLetter(token[0]))
            {
                builder.Append(char.ToUpperInvariant(token[0]));
            }
        }

        return builder.ToString();
    }

    private static string? ExtractApproachName(string transcript)
    {
        if (ContainsPhrase(transcript, "ils"))
        {
            return "ILS";
        }

        if (ContainsPhrase(transcript, "rnav") || ContainsPhrase(transcript, "r nav"))
        {
            return "RNAV";
        }

        if (ContainsPhrase(transcript, "visual"))
        {
            return "Visual";
        }

        if (ContainsPhrase(transcript, "vor"))
        {
            return "VOR";
        }

        return null;
    }

    private static string? ExtractStand(string transcript)
    {
        foreach (string keyword in new[] { "stand", "gate" })
        {
            int index = transcript.IndexOf(keyword, StringComparison.Ordinal);
            if (index < 0)
            {
                continue;
            }

            string remainder = transcript[(index + keyword.Length)..].Trim();
            string[] tokens = remainder.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                continue;
            }

            var builder = new StringBuilder();
            foreach (string token in tokens.Take(2))
            {
                if (PhoneticAlphabet.TryGetLetter(token, out char letter))
                {
                    builder.Append(letter);
                }
                else if (token.Length <= 3 && token.All(char.IsLetterOrDigit))
                {
                    builder.Append(token.ToUpperInvariant());
                }
                else
                {
                    break;
                }
            }

            string result = builder.ToString();
            if (result.Length is >= 2 and <= 4)
            {
                return result;
            }
        }

        return null;
    }

    private static string? ExtractPushbackDirection(string transcript)
    {
        bool mentionsPushback = ContainsPhrase(transcript, "pushback")
            || ContainsPhrase(transcript, "push back")
            || ContainsPhrase(transcript, "push and start");
        if (!mentionsPushback)
        {
            return null;
        }

        if (ContainsPhrase(transcript, "tail to the left") || ContainsPhrase(transcript, "tail left"))
        {
            return "tail_left";
        }

        if (ContainsPhrase(transcript, "tail to the right") || ContainsPhrase(transcript, "tail right"))
        {
            return "tail_right";
        }

        string[] anchors = ["pushback ", "push back ", "push and start ", "facing ", "face "];
        foreach (string anchor in anchors)
        {
            int index = transcript.IndexOf(anchor, StringComparison.Ordinal);
            if (index < 0)
            {
                continue;
            }

            string remainder = transcript[(index + anchor.Length)..];
            string candidate = string.Join(' ', remainder.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(4));
            string? direction = NormalizeDirection(candidate);
            if (direction is not null)
            {
                return direction;
            }

            direction = NormalizeDirection(remainder.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
            if (direction is not null)
            {
                return direction;
            }
        }

        return null;
    }

    private static string? NormalizeDirection(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return null;
        }

        string[] tokens = candidate.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (string word in DirectionWords)
        {
            if (tokens.Contains(word, StringComparer.Ordinal))
            {
                return word;
            }
        }

        string single = candidate.Trim().ToLowerInvariant();
        if (single.Length == 1)
        {
            return single switch
            {
                "n" => "north", "e" => "east", "s" => "south", "w" => "west",
                _ => null,
            };
        }

        return null;
    }

    private static List<PilotReadbackMatch> BuildReadbackItems(EnglishPilotIntentEntities entities)
    {
        var items = new List<PilotReadbackMatch>();

        if (entities.Runway is { Length: > 0 } runway)
        {
            items.Add(new PilotReadbackMatch
            {
                Type = entities.MentionsHoldShort ? "HoldShortRunway" : "Runway",
                NormalizedValue = runway,
            });

            if (entities.MentionsHoldShort)
            {
                items.Add(new PilotReadbackMatch { Type = "Runway", NormalizedValue = runway });
            }
        }

        if (entities.AltitudeFeet is int altitude)
        {
            string value = altitude.ToString(CultureInfo.InvariantCulture);
            items.Add(new PilotReadbackMatch { Type = "InitialAltitude", NormalizedValue = value });
            items.Add(new PilotReadbackMatch { Type = "CruiseAltitude", NormalizedValue = value });
        }

        if (entities.Squawk is { Length: > 0 } squawk)
        {
            items.Add(new PilotReadbackMatch { Type = "Squawk", NormalizedValue = squawk });
        }

        if (entities.FrequencyMHz is decimal frequency)
        {
            items.Add(new PilotReadbackMatch
            {
                Type = "Frequency",
                NormalizedValue = frequency.ToString("0.000", CultureInfo.InvariantCulture),
            });
        }

        if (entities.HeadingDegrees is int heading)
        {
            items.Add(new PilotReadbackMatch
            {
                Type = "Heading",
                NormalizedValue = heading.ToString("000", CultureInfo.InvariantCulture),
            });
        }

        if (entities.Taxiways.Count > 0)
        {
            items.Add(new PilotReadbackMatch
            {
                Type = "TaxiRoute",
                NormalizedValue = string.Join(",", entities.Taxiways),
            });
        }

        if (entities.ApproachName is { Length: > 0 } approach)
        {
            items.Add(new PilotReadbackMatch { Type = "ApproachName", NormalizedValue = approach });
        }

        return items;
    }
}

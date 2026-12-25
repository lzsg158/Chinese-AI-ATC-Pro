using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic checklist state for one aircraft/class. Reading an item aloud
/// and manually confirming it share the same item state; reading never confirms.
/// </summary>
public sealed class CopilotChecklistSession
{
    private readonly CopilotChecklistLibrary _library;
    private readonly Dictionary<CopilotChecklistPhase, List<CopilotChecklistItemState>> _states = new();
    private string _message = "检查单已就绪，等待读取或手动确认。";

    public CopilotChecklistSession(ChecklistAircraftClass aircraftClass = ChecklistAircraftClass.SinglePiston,
        CopilotChecklistLibrary? library = null)
    {
        _library = library ?? CopilotChecklistLibrary.Default;
        if (!Enum.IsDefined(typeof(ChecklistAircraftClass), aircraftClass))
        {
            throw new ArgumentOutOfRangeException(nameof(aircraftClass));
        }

        AircraftClass = aircraftClass;
        ResetAll();
    }

    public ChecklistAircraftClass AircraftClass { get; private set; }
    public CopilotChecklistPhase Phase { get; private set; } = CopilotChecklistPhase.Preflight;

    public CopilotChecklistActionResult SetAircraftClass(ChecklistAircraftClass aircraftClass)
    {
        if (!Enum.IsDefined(typeof(ChecklistAircraftClass), aircraftClass))
        {
            return Rejected("未知机型类别，检查单未切换。");
        }

        if (aircraftClass == AircraftClass)
        {
            return new CopilotChecklistActionResult
            {
                Status = CopilotChecklistActionStatus.NoItem,
                Message = "当前已是该机型类别。",
                Snapshot = Snapshot()
            };
        }

        AircraftClass = aircraftClass;
        Phase = CopilotChecklistPhase.Preflight;
        ResetAll();
        _message = "已切换机型类别，所有阶段回到待确认。";
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.Reset,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    /// <summary>
    /// Revalidates the checklist after the simulator aircraft identity changed.
    /// Operator links may supply the new class; otherwise the previously
    /// confirmed class is reused only as an explicit local choice and every
    /// confirmation is cleared. No class is inferred from an aircraft title.
    /// </summary>
    public CopilotChecklistActionResult RevalidateForAircraftChange(ChecklistAircraftClass? aircraftClass = null)
    {
        if (aircraftClass is { } requested && !Enum.IsDefined(requested))
        {
            return Rejected("未知机型类别，检查单未重验。");
        }

        if (aircraftClass is { } next)
            AircraftClass = next;
        Phase = CopilotChecklistPhase.Preflight;
        ResetAll();
        _message = aircraftClass is null
            ? "机模身份已变化；检查单已清空确认并回到航前阶段，请重新确认机型类别。"
            : "机模身份已变化；检查单已切换/重验并回到航前阶段，所有检查项需重新确认。";
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.Reset,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    public CopilotChecklistActionResult SetPhase(CopilotChecklistPhase phase)
    {
        if (!Enum.IsDefined(typeof(CopilotChecklistPhase), phase))
        {
            return Rejected("未知飞行阶段，检查单未切换。");
        }

        if (phase == Phase)
        {
            return new CopilotChecklistActionResult
            {
                Status = CopilotChecklistActionStatus.NoItem,
                Message = "当前已处于该飞行阶段。",
                Snapshot = Snapshot()
            };
        }

        var newIndex = (int)phase;
        var oldIndex = (int)Phase;
        if (newIndex <= oldIndex)
        {
            // Returning to or before the current phase must invalidate that phase
            // and everything that depends on it (approach/landing included).
            foreach (var affected in Enum.GetValues<CopilotChecklistPhase>().Where(p => (int)p >= newIndex))
            {
                ResetPhase(affected);
            }
        }

        Phase = phase;
        _message = phase is CopilotChecklistPhase.Approach or CopilotChecklistPhase.Landing
            ? "已进入进近/着陆阶段，请重新核对并确认着陆构型。"
            : "已切换飞行阶段，当前阶段检查项需逐项确认。";
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.PhaseChanged,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    public CopilotChecklistActionResult ReadCurrent()
    {
        var state = CurrentState(out var allConfirmed);
        if (state is null)
        {
            _message = allConfirmed ? "当前阶段检查项已全部确认。" : "当前阶段没有检查项。";
            return new CopilotChecklistActionResult
            {
                Status = allConfirmed ? CopilotChecklistActionStatus.PhaseComplete : CopilotChecklistActionStatus.NoItem,
                Message = _message,
                Snapshot = Snapshot()
            };
        }

        if (state.Status == CopilotChecklistItemStatus.Pending)
        {
            state.Status = CopilotChecklistItemStatus.ReadOut;
        }

        _message = $"已读取：{state.Definition.Prompt}。读取不会自动确认。";
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.Read,
            Message = _message,
            SpokenText = state.Definition.Prompt,
            Snapshot = Snapshot()
        };
    }

    public CopilotChecklistActionResult ConfirmCurrent()
    {
        var state = CurrentState(out var allConfirmed);
        if (state is null)
        {
            _message = allConfirmed ? "当前阶段检查项已全部确认。" : "当前阶段没有检查项。";
            return new CopilotChecklistActionResult
            {
                Status = allConfirmed ? CopilotChecklistActionStatus.PhaseComplete : CopilotChecklistActionStatus.NoItem,
                Message = _message,
                Snapshot = Snapshot()
            };
        }

        state.Status = CopilotChecklistItemStatus.Confirmed;
        var remaining = _states[Phase].Any(i => i.Status != CopilotChecklistItemStatus.Confirmed);
        _message = remaining
            ? $"已手动确认：{state.Definition.Prompt}。请继续下一项。"
            : $"已手动确认：{state.Definition.Prompt}。当前阶段检查单完成。";
        return new CopilotChecklistActionResult
        {
            Status = remaining ? CopilotChecklistActionStatus.Confirmed : CopilotChecklistActionStatus.PhaseComplete,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    public CopilotChecklistActionResult ResetCurrentPhase()
    {
        ResetPhase(Phase);
        _message = "当前阶段已重置，所有检查项回到待确认。";
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.Reset,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    public CopilotChecklistActionResult ReportGoAround()
    {
        ResetPhase(CopilotChecklistPhase.Approach);
        ResetPhase(CopilotChecklistPhase.Landing);
        Phase = CopilotChecklistPhase.Approach;
        _message = "已报告复飞：进近和着陆检查项已重置，需要重新核对着陆构型。";
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.Reset,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    public CopilotChecklistSnapshot Snapshot()
    {
        var items = _states[Phase]
            .Select((state, index) => new CopilotChecklistItemState
            {
                Definition = state.Definition,
                Status = state.Status,
                IsCurrent = index == CurrentIndex()
            })
            .ToArray();
        var unfinishedLanding = items
            .Where(i => i.Definition.IsLandingConfiguration && i.Status != CopilotChecklistItemStatus.Confirmed)
            .Select(i => i.Definition.Prompt)
            .ToArray();
        var reminder = Phase is CopilotChecklistPhase.Approach or CopilotChecklistPhase.Landing && unfinishedLanding.Length > 0
            ? $"着陆构型待确认：{string.Join("；", unfinishedLanding)}"
            : null;
        return new CopilotChecklistSnapshot
        {
            AircraftClass = AircraftClass,
            Phase = Phase,
            Title = _library.Find(AircraftClass, Phase)?.Title ?? $"{CopilotChecklistLibrary.GetAircraftClassLabel(AircraftClass)} · {CopilotChecklistLibrary.GetPhaseLabel(Phase)}",
            Items = items,
            CurrentItemId = items.FirstOrDefault(i => i.IsCurrent)?.Definition.Id,
            LandingConfigurationReminder = reminder,
            Message = _message
        };
    }

    private CopilotChecklistActionResult Rejected(string message)
    {
        _message = message;
        return new CopilotChecklistActionResult
        {
            Status = CopilotChecklistActionStatus.Rejected,
            Message = _message,
            Snapshot = Snapshot()
        };
    }

    private CopilotChecklistItemState? CurrentState(out bool allConfirmed)
    {
        var states = _states[Phase];
        allConfirmed = states.Count > 0 && states.All(i => i.Status == CopilotChecklistItemStatus.Confirmed);
        return states.FirstOrDefault(i => i.Status != CopilotChecklistItemStatus.Confirmed);
    }

    private int CurrentIndex()
    {
        var states = _states[Phase];
        for (var i = 0; i < states.Count; i++)
        {
            if (states[i].Status != CopilotChecklistItemStatus.Confirmed)
            {
                return i;
            }
        }

        return -1;
    }

    private void ResetAll()
    {
        _states.Clear();
        foreach (var phase in Enum.GetValues<CopilotChecklistPhase>())
        {
            var definition = _library.Find(AircraftClass, phase);
            _states[phase] = definition?.Items.Select(i => new CopilotChecklistItemState
            {
                Definition = i,
                Status = CopilotChecklistItemStatus.Pending
            }).ToList() ?? [];
        }
    }

    private void ResetPhase(CopilotChecklistPhase phase)
    {
        if (!_states.TryGetValue(phase, out var states))
        {
            return;
        }

        foreach (var state in states)
        {
            state.Status = CopilotChecklistItemStatus.Pending;
        }
    }
}

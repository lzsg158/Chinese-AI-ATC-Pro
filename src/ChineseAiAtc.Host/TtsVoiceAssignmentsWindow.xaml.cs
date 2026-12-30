using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class TtsVoiceAssignmentsWindow : Window
{
    private sealed class SlotRow
    {
        public AudioRole Role { get; init; }
        public AtcStation Station { get; init; }
        public string Label { get; init; } = string.Empty;
        public string VoiceType { get; set; } = string.Empty;
        public int Volume { get; set; } = 80;
        public double Speed { get; set; } = 1.0;
        public string? Style { get; set; }

        public override string ToString() => VoiceType.Length == 0
            ? Label + "（未配置）"
            : $"{Label} → {VoiceType}，音量 {Volume}，语速 {Speed:0.0}" +
              (string.IsNullOrWhiteSpace(Style) ? string.Empty : $"，风格 {Style}");
    }

    private sealed class VoiceOption
    {
        public string? VoiceType { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private readonly HostDoubaoTtsSettingsWorkspace _workspace;
    private readonly DoubaoTtsSettings _settings;
    private readonly List<SlotRow> _rows = new();
    private bool _loading;
    private SlotRow? _current;

    internal TtsVoiceAssignmentsWindow(HostDoubaoTtsSettingsWorkspace workspace, DoubaoTtsSettings settings)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        InitializeComponent();
        Loaded += Window_Loaded;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        BuildRows();
        var voices = new List<VoiceOption> { new() { VoiceType = null, Label = "（不配置）" } };
        voices.AddRange((_settings.AuthorizedVoiceTypes ?? Array.Empty<string>())
            .Select(v => new VoiceOption { VoiceType = v, Label = v }));
        VoiceCombo.ItemsSource = voices;
        AssignmentList.ItemsSource = _rows;
        _loading = true;
        if (_rows.Count > 0)
            AssignmentList.SelectedIndex = 0;
        _loading = false;
        _current = _rows.FirstOrDefault();
        if (_current is not null)
            LoadEditor(_current);
    }

    private void BuildRows()
    {
        var stations = new (AtcStation Station, string Label)[]
        {
            (AtcStation.ClearanceDelivery, "放行"),
            (AtcStation.Ground, "地面"),
            (AtcStation.Apron, "机坪"),
            (AtcStation.Tower, "塔台"),
            (AtcStation.Departure, "离场"),
            (AtcStation.Approach, "进近"),
            (AtcStation.Center, "区调")
        };
        foreach (var (station, label) in stations)
            AddRow(AudioRole.AtcController, station, "管制-" + label);

        var roles = new (AudioRole Role, string Label)[]
        {
            (AudioRole.Copilot, "副驾驶"),
            (AudioRole.Captain, "机长"),
            (AudioRole.Purser, "乘务长"),
            (AudioRole.CabinCrew, "客舱乘务员"),
            (AudioRole.SystemAlert, "系统警报"),
            (AudioRole.Atis, "ATIS"),
            (AudioRole.TerminalAnnouncement, "候机楼广播")
        };
        foreach (var (role, label) in roles)
            AddRow(role, AtcStation.Unknown, label);
    }

    private void AddRow(AudioRole role, AtcStation station, string label)
    {
        var existing = (_settings.VoiceAssignments ?? Array.Empty<TtsVoiceAssignment>())
            .FirstOrDefault(a => a.Role == role && a.Station == station);
        _rows.Add(new SlotRow
        {
            Role = role,
            Station = station,
            Label = label,
            VoiceType = existing?.VoiceType ?? string.Empty,
            Volume = existing?.Volume ?? 80,
            Speed = existing?.Speed ?? 1.0,
            Style = existing?.Style
        });
    }

    private void AssignmentList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;
        var next = AssignmentList.SelectedItem as SlotRow;
        if (_current is not null && _current != next && !ReadEditorInto(_current, showMessage: true))
        {
            _loading = true;
            AssignmentList.SelectedItem = _current;
            _loading = false;
            return;
        }
        _current = next;
        if (_current is not null)
            LoadEditor(_current);
    }

    private void LoadEditor(SlotRow row)
    {
        _loading = true;
        var options = VoiceCombo.ItemsSource.Cast<VoiceOption>().ToList();
        VoiceCombo.SelectedItem = options.FirstOrDefault(o =>
            string.Equals(o.VoiceType, row.VoiceType, StringComparison.Ordinal));
        VolumeBox.Text = row.Volume.ToString(CultureInfo.InvariantCulture);
        SpeedBox.Text = row.Speed.ToString("0.0#", CultureInfo.InvariantCulture);
        StyleBox.Text = row.Style ?? string.Empty;
        _loading = false;
    }

    private bool ReadEditorInto(SlotRow row, bool showMessage)
    {
        if (_loading)
            return true;
        var option = VoiceCombo.SelectedItem as VoiceOption;
        var voice = option?.VoiceType ?? string.Empty;
        if (!int.TryParse(VolumeBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var volume)
            || volume is < 0 or > 100)
        {
            if (showMessage)
                StatusText.Text = "音量必须是 0 至 100 的整数。";
            return false;
        }
        if (!double.TryParse(SpeedBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var speed)
            || double.IsNaN(speed) || double.IsInfinity(speed) || speed is < 0.5 or > 2.0)
        {
            if (showMessage)
                StatusText.Text = "语速必须是 0.5 至 2.0 之间的数字。";
            return false;
        }
        var style = string.IsNullOrWhiteSpace(StyleBox.Text) ? null : StyleBox.Text.Trim();
        if (style is { Length: > 64 })
        {
            if (showMessage)
                StatusText.Text = "风格不能超过 64 个字符。";
            return false;
        }
        row.VoiceType = voice;
        row.Volume = volume;
        row.Speed = speed;
        row.Style = style;
        return true;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_current is not null && !ReadEditorInto(_current, showMessage: true))
            return;

        var assignments = _rows
            .Where(r => !string.IsNullOrWhiteSpace(r.VoiceType))
            .Select(r => new TtsVoiceAssignment
            {
                Role = r.Role,
                Station = r.Station,
                VoiceType = r.VoiceType,
                Volume = r.Volume,
                Speed = r.Speed,
                Style = r.Style
            })
            .ToArray();
        var candidate = _settings with { VoiceAssignments = assignments };
        var issues = DoubaoTtsSettingsValidator.Validate(candidate);
        if (issues.Count > 0)
        {
            StatusText.Text = "音色分配无效：" + string.Join("；", issues);
            return;
        }

        var result = _workspace.Save(candidate);
        StatusText.Text = result.Message;
        if (!result.IsSaved)
            return;
        DialogResult = true;
    }

    private void PreviewButton_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "真实语音合成尚未接入，当前无法播放试听；已填写的分配需要保存后供后续适配器使用。";
    }
}

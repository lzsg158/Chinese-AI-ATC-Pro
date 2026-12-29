using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host;

/// <summary>Native WPF orthographic Viewport3D; all facility mesh vertices originate in the Core builder.</summary>
internal sealed class AirportGround3DSurface : Grid
{
    private readonly Viewport3D _viewport = new() { IsHitTestVisible = false };
    private readonly Model3DGroup _visibleModels = new();
    private readonly Dictionary<AirportMapLayerKind, Model3DGroup> _models = [];
    private readonly HashSet<AirportMapLayerKind> _layers = Enum.GetValues<AirportMapLayerKind>()
        .Where(l => l != AirportMapLayerKind.Unknown).ToHashSet();
    private readonly OrthographicCamera _camera = new()
    {
        NearPlaneDistance = AirportGround3DCamera.NearPlaneMeters,
        FarPlaneDistance = AirportGround3DCamera.FarPlaneMeters
    };
    private readonly Canvas _overlay = new() { IsHitTestVisible = false, ClipToBounds = true };
    private readonly Ellipse _marker = new()
    {
        Width = 14, Height = 14, Fill = Brushes.DeepSkyBlue, Stroke = Brushes.White,
        StrokeThickness = 1.5, Visibility = Visibility.Collapsed
    };
    private readonly TextBlock _markerLabel = new()
    {
        Text = "本机（平面投影）", Foreground = Brushes.White,
        Background = Brushes.DarkSlateGray, Visibility = Visibility.Collapsed
    };
    private readonly TextBlock _outside = new()
    {
        Text = "本机在当前视口外", Foreground = Brushes.DeepSkyBlue, Visibility = Visibility.Collapsed
    };
    private AirportGround3DScene? _scene;
    private AirportGround3DCamera? _view;
    private AirportGround3DPoint? _ownship;
    private bool _ownshipVisible = true;
    private bool _fitOnResize = true;
    private Point? _drag;
    private MouseButton _dragButton;
    private bool _mouseEnabled = true;

    public event Action? RenderFailed;

    public bool MouseControlsEnabled
    {
        get => _mouseEnabled;
        set
        {
            _mouseEnabled = value;
            Cursor = value ? Cursors.Hand : Cursors.Arrow;
            if (!value)
            {
                _drag = null;
                if (IsMouseCaptured)
                    ReleaseMouseCapture();
            }
        }
    }

    public AirportGround3DSurface()
    {
        Background = new SolidColorBrush(Color.FromRgb(20, 34, 49));
        ClipToBounds = true;
        Cursor = Cursors.Hand;
        _viewport.Camera = _camera;
        var lighting = new Model3DGroup();
        lighting.Children.Add(new AmbientLight(Color.FromRgb(150, 150, 150)));
        lighting.Children.Add(new DirectionalLight(Colors.White, new Vector3D(-1, 1, -2)));
        _viewport.Children.Add(new ModelVisual3D { Content = lighting });
        _viewport.Children.Add(new ModelVisual3D { Content = _visibleModels });
        Children.Add(_viewport);
        _overlay.Children.Add(_marker);
        _overlay.Children.Add(_markerLabel);
        Canvas.SetLeft(_outside, 12);
        Canvas.SetTop(_outside, 12);
        _overlay.Children.Add(_outside);
        Children.Add(_overlay);

        SizeChanged += (_, _) => TryRender(() =>
        {
            if (_fitOnResize && _scene is not null)
                _view = AirportGround3DCamera.Fit(_scene, Aspect());
            UpdateCamera();
        });
        MouseWheel += (_, e) =>
        {
            if (!MouseControlsEnabled)
                return;
            Zoom(e.Delta > 0 ? .8 : 1.25);
            e.Handled = true;
        };
        MouseDown += (_, e) =>
        {
            if (!MouseControlsEnabled || _view is null
                || e.ChangedButton is not (MouseButton.Left or MouseButton.Right) || !CaptureMouse())
                return;
            _drag = e.GetPosition(this);
            _dragButton = e.ChangedButton;
            e.Handled = true;
        };
        MouseMove += (_, e) =>
        {
            if (!MouseControlsEnabled || _drag is not { } previous)
                return;
            if ((_dragButton == MouseButton.Left ? e.LeftButton : e.RightButton) != MouseButtonState.Pressed)
            {
                _drag = null;
                ReleaseMouseCapture();
                return;
            }
            var current = e.GetPosition(this);
            var dx = current.X - previous.X;
            var dy = current.Y - previous.Y;
            _drag = current;
            if (_dragButton == MouseButton.Left)
                Orbit(dx * .35, -dy * .35);
            else
                Pan(dx, dy);
        };
        MouseUp += (_, e) =>
        {
            if (_drag is not null && e.ChangedButton == _dragButton)
            {
                _drag = null;
                ReleaseMouseCapture();
                e.Handled = true;
            }
        };
        LostMouseCapture += (_, _) => _drag = null;
    }

    public void SetScene(AirportGround3DScene scene)
    {
        if (ReferenceEquals(_scene, scene))
            return;
        // Construct the entire replacement before exposing it to the viewport.
        var groups = new Dictionary<AirportMapLayerKind, Model3DGroup>();
        foreach (var feature in scene.Meshes)
        {
            var mesh = new MeshGeometry3D
            {
                Positions = new Point3DCollection(feature.Vertices.Select(p => new Point3D(p.East, p.North, p.Up))),
                TriangleIndices = new Int32Collection(feature.TriangleIndices)
            };
            mesh.Freeze();
            var material = new DiffuseMaterial(LayerBrush(feature.Layer));
            material.Freeze();
            var model = new GeometryModel3D(mesh, material) { BackMaterial = material };
            model.Freeze();
            if (!groups.TryGetValue(feature.Layer, out var group))
            {
                group = new Model3DGroup();
                groups.Add(feature.Layer, group);
            }
            group.Children.Add(model);
        }
        _models.Clear();
        foreach (var pair in groups)
        {
            pair.Value.Freeze();
            _models.Add(pair.Key, pair.Value);
        }
        _scene = scene;
        _ownship = null;
        UpdateLayers();
        Reset();
    }

    public void SetLayerVisible(AirportMapLayerKind layer, bool visible) => TryRender(() =>
    {
        if (visible) _layers.Add(layer);
        else _layers.Remove(layer);
        UpdateLayers();
    });

    private void UpdateLayers()
    {
        _visibleModels.Children.Clear();
        foreach (var (layer, group) in _models)
            if (_layers.Contains(layer))
                _visibleModels.Children.Add(group);
    }

    public void SetOwnship(AirportGround3DPoint? point) => TryRender(() =>
    {
        _ownship = point;
        UpdateMarker();
    });

    public void SetOwnshipVisible(bool visible) => TryRender(() =>
    {
        _ownshipVisible = visible;
        UpdateMarker();
    });

    public void Reset() => TryRender(() =>
    {
        if (_scene is null)
            return;
        _fitOnResize = true;
        _view = AirportGround3DCamera.Fit(_scene, Aspect());
        UpdateCamera();
    });

    public void Top() => Change(v => v.Top());
    public void Operational() => Change(v => v.Operational());
    public void Orbit(double azimuth, double elevation) => Change(v => v.Orbit(azimuth, elevation));
    public void Zoom(double factor) => Change(v => v.Zoom(factor));
    public void Pan(double dx, double dy) => Change(v => v.Pan(dx, dy, ActualWidth));

    private void Change(Func<AirportGround3DCamera, AirportGround3DCamera> update) => TryRender(() =>
    {
        if (_view is null)
            return;
        _fitOnResize = false;
        _view = update(_view);
        UpdateCamera();
    });

    private double Aspect() => ActualHeight > 0 && ActualWidth > 0 ? ActualWidth / ActualHeight : 1;

    private void UpdateCamera()
    {
        if (_view is null)
            return;
        var pose = _view.Pose();
        _camera.Position = new(pose.Position.East, pose.Position.North, pose.Position.Up);
        _camera.LookDirection = new(pose.LookDirection.East, pose.LookDirection.North, pose.LookDirection.Up);
        _camera.UpDirection = new(pose.UpDirection.East, pose.UpDirection.North, pose.UpDirection.Up);
        _camera.Width = pose.WidthMeters;
        UpdateMarker();
    }

    private void UpdateMarker()
    {
        var screen = _ownshipVisible && _ownship is { } p
            ? _view?.Project(p, ActualWidth, ActualHeight) : null;
        var visible = screen is { } location && location.X >= 0 && location.X <= ActualWidth
            && location.Y >= 0 && location.Y <= ActualHeight;
        _marker.Visibility = _markerLabel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _outside.Visibility = !visible && screen is not null ? Visibility.Visible : Visibility.Collapsed;
        if (visible && screen is { } point)
        {
            // Fixed screen-size symbol at the projected ENU point. No modeled aircraft size/altitude/heading.
            Canvas.SetLeft(_marker, point.X - _marker.Width / 2);
            Canvas.SetTop(_marker, point.Y - _marker.Height / 2);
            Canvas.SetLeft(_markerLabel, point.X + 9);
            Canvas.SetTop(_markerLabel, point.Y - 8);
        }
    }

    private void TryRender(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException
            or System.Runtime.InteropServices.ExternalException or OutOfMemoryException)
        {
            RenderFailed?.Invoke();
        }
    }

    internal static Brush LayerBrush(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => Brushes.LightGray,
        AirportMapLayerKind.Taxiways => Brushes.Goldenrod,
        AirportMapLayerKind.Aprons => Brushes.SteelBlue,
        AirportMapLayerKind.Stands => Brushes.MediumSeaGreen,
        _ => Brushes.White
    };
}

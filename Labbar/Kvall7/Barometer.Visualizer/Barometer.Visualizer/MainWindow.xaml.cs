using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Barometer.Visualizer.Models;
using ScottPlot.WPF;
using SpColor = ScottPlot.Color;

namespace Barometer.Visualizer;

public partial class MainWindow : Window
{
    // Adresser och enhetsfilter anges som miljövariabler, se TelemetrySettings i TelemetryClient.cs.
    private const int MaxPoints = 20_000;

    private readonly ConcurrentQueue<BarometerReading> _incoming = new();
    private readonly DispatcherTimer _uiTimer;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<double> _times = new(); // OADate, delas av alla tre serierna. Alltid sorterad.
    private readonly List<(string DeviceId, long Seq)> _keys = new(); // parallell med _times
    private readonly HashSet<(string DeviceId, long Seq)> _seen = new(); // för avdubblering
    private readonly ChartSeries _pressure;
    private readonly ChartSeries _temperature;
    private readonly ChartSeries _humidity;

    private TelemetryClient? _client;
    private TimeSpan? _window = TimeSpan.FromHours(24); // null = allt
    private BarometerReading? _newest;
    private long _sampleCount;
    private DateTime _lastRefresh = DateTime.MinValue;

    public MainWindow()
    {
        InitializeComponent();

        _pressure = new ChartSeries(PressurePlot, "Lufttryck", "hPa", SpColor.FromHex("#4FC3F7"), minSpan: 2.0);
        _temperature = new ChartSeries(TemperaturePlot, "Temperatur", "°C", SpColor.FromHex("#FF7043"), minSpan: 1.0);
        _humidity = new ChartSeries(HumidityPlot, "Luftfuktighet", "%", SpColor.FromHex("#81C784"), minSpan: 4.0);

        // Uppdatera grafen i klump några gånger per sekund i stället för per meddelande –
        // viktigt när historiken läses in (tusentals värden på en gång).
        _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _uiTimer.Tick += (_, _) => DrainQueue();

        Loaded += (_, _) => StartClient();
        Closing += (_, _) =>
        {
            _uiTimer.Stop();
            _cts.Cancel();
            _client?.Dispose();
        };
    }

    private void StartClient()
    {
        var client = new TelemetryClient(TelemetrySettings.FromEnvironment());
        client.ReadingReceived += r => _incoming.Enqueue(r);
        client.StatusChanged += (status, text) => Dispatcher.InvokeAsync(() => SetStatus(status, text));
        _client = client;

        _uiTimer.Start();
        // Anslutning och historikhämtning körs utanför UI-tråden
        _ = Task.Run(() => client.RunAsync(_cts.Token));
    }

    private void DrainQueue()
    {
        var batch = new List<BarometerReading>();
        while (_incoming.TryDequeue(out var r))
            batch.Add(r);

        var added = false;
        if (batch.Count > 0)
        {
            // Historik, live och omsändningar kan komma i vilken ordning som helst.
            batch.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));

            foreach (var r in batch)
            {
                if (!_seen.Add((r.DeviceId, r.Seq)))
                    continue; // dubblett: historik och live överlappar, eller enheten skickade om

                AddSorted(r);
                added = true;
                _sampleCount++;

                // Korten visar det nyaste värdet, inte det som råkade komma sist
                if (_newest is null || r.Timestamp >= _newest.Timestamp)
                    _newest = r;
            }
        }

        // Rita bara om vid nytt data, eller var 10:e sekund så att tidsfönstret glider fram.
        // (Då går det också att zooma/panorera med musen mellan uppdateringarna.)
        if (!added && DateTime.Now - _lastRefresh < TimeSpan.FromSeconds(10))
            return;

        TrimOldPoints();

        if (added && _newest is { } latest)
        {
            PressureValue.Text = $"{latest.PressureHpa:F1} hPa";
            TemperatureValue.Text = $"{latest.TemperatureC:F1} °C";
            HumidityValue.Text = $"{latest.HumidityPercent:F1} %";
            LastUpdateText.Text = $"Senast: {latest.Timestamp:yyyy-MM-dd HH:mm:ss}";
            SampleCountText.Text = $"Mätvärden: {_sampleCount}";
            SenderText.Text = latest.DeviceId;
        }

        RefreshPlots();
    }

    /// <summary>Sätter in ett värde på rätt plats så att tidslistan hela tiden är sorterad.</summary>
    private void AddSorted(BarometerReading r)
    {
        var t = r.Timestamp.ToOADate();

        // Vanligaste fallet: nytt värde sist. Annars (försenat värde, historik efter live) binärsök.
        var index = _times.Count;
        if (index > 0 && t < _times[^1])
        {
            index = _times.BinarySearch(t);
            if (index < 0) index = ~index;
        }

        _times.Insert(index, t);
        _keys.Insert(index, (r.DeviceId, r.Seq));
        _pressure.Values.Insert(index, r.PressureHpa);
        _temperature.Values.Insert(index, r.TemperatureC);
        _humidity.Values.Insert(index, r.HumidityPercent);
    }

    private void TrimOldPoints()
    {
        var excess = _times.Count - MaxPoints;
        if (excess <= 0) return;

        for (var i = 0; i < excess; i++)
            _seen.Remove(_keys[i]);

        _times.RemoveRange(0, excess);
        _keys.RemoveRange(0, excess);
        _pressure.Values.RemoveRange(0, excess);
        _temperature.Values.RemoveRange(0, excess);
        _humidity.Values.RemoveRange(0, excess);
    }

    private void RefreshPlots()
    {
        _lastRefresh = DateTime.Now;
        if (_times.Count == 0) return;

        var right = DateTime.Now.ToOADate();
        var left = _window is { } w
            ? DateTime.Now.Subtract(w).ToOADate()
            : _times[0];

        // Lite luft på höger sida så att senaste punkten inte hamnar i kanten
        var pad = (right - left) * 0.01;

        // Första index som ligger inom tidsfönstret (listan är sorterad)
        var first = _times.BinarySearch(left);
        if (first < 0) first = ~first;

        foreach (var series in new[] { _pressure, _temperature, _humidity })
        {
            series.EnsureScatter(_times);
            series.SetLimits(left, right + pad, first);
        }
    }

    private void WindowSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (WindowSelector.SelectedItem is not ComboBoxItem { Tag: string tag }) return;

        var hours = int.Parse(tag);
        _window = hours > 0 ? TimeSpan.FromHours(hours) : null;

        // Anropas även under InitializeComponent, innan serierna finns
        if (_pressure is not null)
            RefreshPlots();
    }

    private void SetStatus(ConnectionStatus status, string text)
    {
        StatusDot.Fill = status switch
        {
            ConnectionStatus.Connected => Brushes.LimeGreen,
            ConnectionStatus.Error => Brushes.Red,
            _ => Brushes.Orange,
        };
        StatusText.Text = text;
    }

    /// <summary>
    /// Ett diagram (WpfPlot) med en tidsserie och mörkt tema som matchar LSM6DSOX-visualiseraren.
    /// </summary>
    private sealed class ChartSeries
    {
        private readonly WpfPlot _plot;
        private readonly string _label;
        private readonly SpColor _color;
        private readonly double _minSpan;
        private ScottPlot.Plottables.Scatter? _scatter;

        public List<double> Values { get; } = new();

        public ChartSeries(WpfPlot plot, string title, string unit, SpColor color, double minSpan)
        {
            _plot = plot;
            _label = $"{title} ({unit})";
            _color = color;
            _minSpan = minSpan;

            var p = plot.Plot;
            p.FigureBackground.Color = SpColor.FromHex("#1E1E1E");
            p.DataBackground.Color = SpColor.FromHex("#252526");
            p.Axes.Color(SpColor.FromHex("#BBBBBB"));
            p.Grid.MajorLineColor = SpColor.FromHex("#3A3A3A");
            p.Axes.DateTimeTicksBottom();
            p.YLabel(_label);
            plot.Refresh();
        }

        /// <summary>Skapas först när det finns data – ScottPlot gillar inte tomma serier.</summary>
        public void EnsureScatter(List<double> times)
        {
            if (_scatter is not null) return;

            _scatter = _plot.Plot.Add.Scatter(times, Values);
            _scatter.Color = _color;
            _scatter.LineWidth = 2;
            _scatter.MarkerSize = 0;
        }

        public void SetLimits(double left, double right, int firstVisible)
        {
            // Y-skala efter de punkter som syns i fönstret
            double min = double.MaxValue, max = double.MinValue;
            for (var i = firstVisible; i < Values.Count; i++)
            {
                min = Math.Min(min, Values[i]);
                max = Math.Max(max, Values[i]);
            }

            if (min > max)
            {
                // Inget i fönstret – visa senaste värdet
                min = max = Values[^1];
            }

            var span = Math.Max(max - min, _minSpan);
            var mid = (max + min) / 2;
            var bottom = mid - span * 0.6;
            var top = mid + span * 0.6;

            _plot.Plot.Axes.SetLimits(left, right, bottom, top);
            _plot.Refresh();
        }
    }
}

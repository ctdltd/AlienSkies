using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms.Design;
using AlienSkies.Rendering;

namespace AlienSkies.Screensaver.Settings;

/// <summary>
/// PropertyGrid drop-down for <see cref="SaverSettings.TourListFile"/>: "None", "Browse for a file…", and the
/// ready-made tours in the repository's tours folder on GitHub. Choosing a GitHub tour downloads it into the
/// <c>tours</c> folder next to settings.json (<see cref="OnlineTours.DefaultFolder"/>) and sets the setting to that
/// copy; tours downloaded before are listed even when GitHub can't be reached. Attached by name from SaverSettings.
/// </summary>
public sealed class TourListEditor : UITypeEditor
{
    public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext? context) => UITypeEditorEditStyle.DropDown;

    public override bool IsDropDownResizable => true;

    public override object? EditValue(ITypeDescriptorContext? context, IServiceProvider provider, object? value)
    {
        if (provider.GetService(typeof(IWindowsFormsEditorService)) is not IWindowsFormsEditorService service)
            return value;

        string current = value?.ToString() ?? "";
        object? result = value;
        bool browse = false;
        using (var picker = new Picker(current, OnlineTours.DefaultFolder))
        {
            picker.Chosen += path => { result = path; service.CloseDropDown(); };
            picker.Browse += () => { browse = true; service.CloseDropDown(); };
            picker.Cancelled += service.CloseDropDown;
            service.DropDownControl(picker);
        }

        if (browse)
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Tour list file",
                Filter = "Tour lists (*.csv)|*.csv|All files (*.*)|*.*",
                CheckFileExists = true,
            };
            if (current.Length > 0 && Path.GetDirectoryName(current) is { } dir && Directory.Exists(dir))
                dialog.InitialDirectory = dir;
            if (dialog.ShowDialog() == DialogResult.OK) result = dialog.FileName;
        }
        return result;
    }

    private abstract record Row(string Text)
    {
        public override string ToString() => Text;
    }
    private sealed record NoneRow() : Row("(None: tour the whole catalog)");
    private sealed record BrowseRow() : Row("Browse for a file…");
    private sealed record StatusRow(string Message) : Row(Message);
    private sealed record TourRow(OnlineTour Tour) : Row(Tour.IsDownloaded ? Tour.Title + "   (downloaded)" : Tour.Title + "   (GitHub)");

    private sealed class Picker : UserControl
    {
        private readonly string _current;
        private readonly string _folder;
        private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
        private readonly CancellationTokenSource _cancel = new();
        private IReadOnlyList<OnlineTour> _tours = [];
        private string _status = "Looking for tours on GitHub…";
        private bool _busy;

        public event Action<string>? Chosen;
        public event Action? Browse;
        public event Action? Cancelled;

        public Picker(string current, string folder)
        {
            _current = current;
            _folder = folder;
            Size = new Size(LogicalToDeviceUnits(340), LogicalToDeviceUnits(320));
            Controls.Add(_list);
            ActiveControl = _list;

            // Tours already downloaded show at once; GitHub's list fills in when it arrives.
            _tours = OnlineTours.Merge([], folder);
            Fill();

            _list.MouseClick += (_, e) =>
            {
                if (_list.IndexFromPoint(e.Location) >= 0) Choose();
            };
            HandleCreated += async (_, _) => await LoadAsync();
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Enter: Choose(); return true;
                case Keys.Escape: Cancelled?.Invoke(); return true;
                default: return base.ProcessDialogKey(keyData);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _cancel.Cancel(); _cancel.Dispose(); }
            base.Dispose(disposing);
        }

        private async Task LoadAsync()
        {
            try
            {
                var (tours, error) = await OnlineTours.ListAsync(_folder, cancel: _cancel.Token);
                if (IsDisposed) return;
                _tours = tours;
                _status = error ?? "";
                Fill();
            }
            catch (OperationCanceledException) { }
        }

        private void Fill()
        {
            var keep = _list.SelectedItem as Row;
            _list.BeginUpdate();
            _list.Items.Clear();
            _list.Items.Add(new NoneRow());
            _list.Items.Add(new BrowseRow());
            if (_status.Length > 0) _list.Items.Add(new StatusRow(_status));
            foreach (var tour in _tours) _list.Items.Add(new TourRow(tour));
            _list.EndUpdate();

            // Select what was selected, else the current setting, else nothing.
            int index = -1;
            for (int i = 0; i < _list.Items.Count && index < 0; i++)
            {
                var row = (Row)_list.Items[i];
                if (keep is not null ? Same(row, keep) : IsCurrent(row)) index = i;
            }
            if (index >= 0) _list.SelectedIndex = index;
        }

        private static bool Same(Row a, Row b) => (a, b) switch
        {
            (TourRow x, TourRow y) => string.Equals(x.Tour.FileName, y.Tour.FileName, StringComparison.OrdinalIgnoreCase),
            _ => a.GetType() == b.GetType(),
        };

        private bool IsCurrent(Row row) => row switch
        {
            NoneRow => _current.Length == 0,
            TourRow t => t.Tour.LocalPath is { } p && string.Equals(Path.GetFullPath(p), SafeFullPath(_current), StringComparison.OrdinalIgnoreCase),
            _ => false,
        };

        private static string SafeFullPath(string path)
        {
            try { return path.Length == 0 ? "" : Path.GetFullPath(path); }
            catch (Exception) { return path; }
        }

        private async void Choose()
        {
            if (_busy) return;
            switch (_list.SelectedItem)
            {
                case NoneRow: Chosen?.Invoke(""); break;
                case BrowseRow: Browse?.Invoke(); break;
                case TourRow { Tour: var tour }:
                    _busy = true;
                    _status = $"Downloading {tour.Title}…";
                    Fill();
                    try
                    {
                        var path = await OnlineTours.DownloadAsync(tour, _folder, cancel: _cancel.Token);
                        if (!IsDisposed) Chosen?.Invoke(path);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception e) when (!IsDisposed)
                    {
                        // Offline but downloaded before: use the copy we have.
                        if (tour.LocalPath is { } local) { Chosen?.Invoke(local); return; }
                        _status = $"Couldn't download {tour.Title}: {e.Message}";
                        _busy = false;
                        Fill();
                    }
                    break;
            }
        }
    }
}

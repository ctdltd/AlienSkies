using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Rendering;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;

namespace AlienSkies.Droid;

/// <summary>
/// The app's launcher screen and the settings page for both the screen saver and the live wallpaper. Builds its form from the same
/// <see cref="SaverSettings"/> attributes the Windows PropertyGrid uses ([Category], [DisplayName],
/// [Description]), so both platforms stay in step automatically. Properties with a list of
/// standard values (the planet) appear as drop-downs. Imaginary planets get their own add/remove section, each
/// generated the same way from <see cref="ImaginaryPlanet"/>. Changes are saved when you leave.
/// </summary>
[Activity(
    Name = "com.certificationtoolanddie.alienskies.SettingsActivity",
    Label = "Alien Skies",
    MainLauncher = true,
    Exported = true,
    Theme = "@android:style/Theme.DeviceDefault")]
public sealed class SettingsActivity : Activity
{
    /// <summary>Windows-only settings that make no sense on a phone.</summary>
    private static readonly HashSet<string> Hidden = [nameof(SaverSettings.PanoramaAcrossMonitors)];

    private readonly List<Action> _readers = [];
    private SaverSettings _settings = new();
    private float _dp;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        AppSetup.EnsureInitialized(this);
        _settings = SaverSettings.Load();
        _dp = Resources!.DisplayMetrics!.Density;

        var form = new LinearLayout(this) { Orientation = Orientation.Vertical };
        form.SetPadding(Px(16), Px(12), Px(16), Px(32));

        AddIntro(form);
        AddButtons(form);

        var properties = typeof(SaverSettings)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && !Hidden.Contains(p.Name))
            .GroupBy(p => p.GetCustomAttribute<CategoryAttribute>()?.Category ?? "Other")
            .OrderBy(g => g.Key, StringComparer.Ordinal);

        foreach (var group in properties)
        {
            form.AddView(Heading(StripOrderPrefix(group.Key)));
            foreach (var property in group)
            {
                if (property.PropertyType == typeof(List<ImaginaryPlanet>)) AddImaginaryPlanets(form, property);
                else form.AddView(Editor(property, _settings));
            }
        }

        AddAbout(form);

        // Android 15+ draws every app edge to edge, under the status bar and the navigation buttons. Pad the page by
        // those bars (and a display cutout, or the keyboard while typing) so the top and bottom stay visible and the
        // page still scrolls behind the bars. On older versions the window stops at the bars and the insets are zero.
        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.SetClipToPadding(false);
        scroll.SetOnApplyWindowInsetsListener(new PadForSystemBars());
        scroll.AddView(form);
        SetContentView(scroll);
    }

    /// <summary>
    /// Pads the view by however much of it the system bars (or cutout, or keyboard) cover. Measured against where the
    /// view actually sits, so an action bar that already keeps it below the status bar isn't counted twice.
    /// </summary>
    private sealed class PadForSystemBars : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View view, WindowInsets insets)
        {
            int left, top, right, bottom;
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var bars = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout() | WindowInsets.Type.Ime());
                (left, top, right, bottom) = (bars.Left, bars.Top, bars.Right, bars.Bottom);
            }
            else
            {
#pragma warning disable CA1422 // the pre-Android 11 way, used only there
                (left, top, right, bottom) = (insets.SystemWindowInsetLeft, insets.SystemWindowInsetTop,
                    insets.SystemWindowInsetRight, insets.SystemWindowInsetBottom);
#pragma warning restore CA1422
            }
            // Insets arrive before layout, so work out the overlap once the view has its place in the window.
            view.Post(() =>
            {
                var at = new int[2];
                view.GetLocationInWindow(at);
                var window = view.RootView!;
                view.SetPadding(
                    Math.Max(0, left - at[0]),
                    Math.Max(0, top - at[1]),
                    Math.Max(0, right - (window.Width - at[0] - view.Width)),
                    Math.Max(0, bottom - (window.Height - at[1] - view.Height)));
            });
            return insets;
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        WallpaperSwitch.RememberCurrent(this);
    }

    protected override void OnPause()
    {
        Persist();
        base.OnPause();
    }

    private void Persist()
    {
        var selected = _settings.SelectedImaginaryPlanet();
        var oldName = selected?.DisplayName;
        foreach (var read in _readers) read();
        _settings.FollowRename(selected, oldName);
        _settings.Save();
    }

    // ---- header ------------------------------------------------------------

    private void AddIntro(LinearLayout form)
    {
        var intro = new TextView(this)
        {
            Text = "The night sky as seen from a planet orbiting another star.\n\n" +
                   "To use as a screen saver: Settings → Display → Screen saver → Alien Skies. " +
                   "It shows while the device is charging or docked.\n\n" +
                   "It also works as a live wallpaper: swiping between home-screen pages pans across the horizon. " +
                   "\"Turn off live wallpaper\" takes it off again.",
        };
        intro.SetPadding(0, 0, 0, Px(8));
        form.AddView(intro);
    }

    private void AddButtons(LinearLayout form)
    {
        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };

        var preview = new Button(this) { Text = "Preview" };
        preview.Click += (_, _) =>
        {
            Persist();
            StartActivity(new Intent(this, typeof(PreviewActivity)));
        };
        row.AddView(preview);

        var screenSaver = new Button(this) { Text = "Screen saver settings" };
        screenSaver.Click += (_, _) => TryStart(new Intent("android.settings.DREAM_SETTINGS"),
            "This device has no screen saver settings page.");
        row.AddView(screenSaver);

        form.AddView(row);

        var wallpaper = new Button(this) { Text = "Set as live wallpaper" };
        wallpaper.Click += (_, _) =>
        {
            Persist();
            WallpaperSwitch.RememberCurrent(this);
            OpenLiveWallpaper(new ComponentName(this, Java.Lang.Class.FromType(typeof(AlienSkiesWallpaper))));
        };
        form.AddView(wallpaper);

        var wallpaperOff = new Button(this) { Text = "Turn off live wallpaper" };
        wallpaperOff.Click += (_, _) => TurnOffWallpaper();
        form.AddView(wallpaperOff);

        var reset = new Button(this) { Text = "Reset to defaults" };
        reset.Click += (_, _) => new AlertDialog.Builder(this)
            .SetTitle("Reset to defaults")!
            .SetMessage("Put every setting back to its default? Your imaginary planets are kept.")!
            .SetPositiveButton("Reset", (_, _) => ResetToDefaults())!
            .SetNegativeButton("Cancel", (_, _) => { })!
            .Show();
        form.AddView(reset);
    }

    /// <summary>Opens the system's page for a live wallpaper, where the user confirms it.</summary>
    private void OpenLiveWallpaper(ComponentName component)
    {
        var intent = new Intent(WallpaperManager.ActionChangeLiveWallpaper);
        intent.PutExtra(WallpaperManager.ExtraLiveWallpaperComponent, component);
        TryStart(intent, "This device does not support live wallpapers.");
    }

    /// <summary>
    /// Offers the way back from the live wallpaper: the live wallpaper used before, if there was one, or else choosing
    /// a picture again (apps can't read the old one, see <see cref="WallpaperSwitch"/>), or the phone's default.
    /// </summary>
    private void TurnOffWallpaper()
    {
        var dialog = new AlertDialog.Builder(this).SetTitle("Turn off live wallpaper")!
            .SetNegativeButton("Cancel", (_, _) => { })!;

        if (!WallpaperSwitch.IsOn(this))
        {
            dialog.SetMessage("Alien Skies isn't your wallpaper at the moment.\n\n" +
                              "To turn off the screen saver, use \"Screen saver settings\".")!
                .SetPositiveButton("Choose wallpaper", (_, _) => ChooseWallpaper())!
                .Show();
            return;
        }

        if (WallpaperSwitch.Previous(this) is { } previous)
        {
            dialog.SetMessage($"Your wallpaper before Alien Skies was \"{previous.Label}\". To bring it back, confirm it on the next screen.")!
                .SetPositiveButton("Bring it back", (_, _) => OpenLiveWallpaper(previous.Component));
        }
        else
        {
            dialog.SetMessage("Android doesn't let apps save the picture you had before, so Alien Skies can't put it back for you. " +
                              "Choose it again, or use the phone's default wallpaper.")!
                .SetPositiveButton("Choose wallpaper", (_, _) => ChooseWallpaper());
        }
        dialog.SetNeutralButton("Phone's default", (_, _) =>
            Toast.MakeText(this, WallpaperSwitch.ResetToDefault(this)
                ? "Alien Skies wallpaper is off."
                : "This phone didn't allow the change. Choose another wallpaper in the phone's settings.", ToastLength.Long)!.Show())!
            .Show();
    }

    private void ChooseWallpaper() => TryStart(new Intent(Intent.ActionSetWallpaper),
        "This device has no wallpaper picker.");

    private void ResetToDefaults()
    {
        Persist(); // keep any imaginary-planet edits still on screen
        _readers.Clear(); // so the rebuild's OnPause doesn't write the old values back over the defaults
        _settings.ResetToDefaults();
        _settings.Save();
        Recreate();
    }

    /// <summary>Copyright, GPL notice and credits at the foot of the page, with tappable links.</summary>
    private void AddAbout(LinearLayout form)
    {
        form.AddView(Heading("About"));
        // The link mask applies only to text set after it, so set it first.
        var about = new TextView(this) { AutoLinkMask = Android.Text.Util.MatchOptions.WebUrls };
        about.Text = AboutInfo.Text();
        about.SetTextSize(Android.Util.ComplexUnitType.Sp, 12);
        form.AddView(about);
    }

    private void TryStart(Intent intent, string failureMessage)
    {
        try { StartActivity(intent); }
        catch (ActivityNotFoundException) { Toast.MakeText(this, failureMessage, ToastLength.Long)!.Show(); }
    }

    // ---- imaginary planets ---------------------------------------------------

    private void AddImaginaryPlanets(LinearLayout form, PropertyInfo property)
    {
        var help = property.GetCustomAttribute<DescriptionAttribute>()?.Description;
        form.AddView(Heading(property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? property.Name, 16));
        if (help is not null) form.AddView(Hint(help));

        var fields = typeof(ImaginaryPlanet)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false)
            .ToArray();

        var planets = _settings.ImaginaryPlanets;
        for (int i = 0; i < planets.Count; i++)
        {
            var planet = planets[i];
            var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
            card.SetPadding(Px(12), Px(4), 0, Px(8));
            card.AddView(Heading($"{i + 1}. {planet.DisplayName}", 15));
            foreach (var field in fields) card.AddView(Editor(field, planet));

            var remove = new Button(this) { Text = "Remove this planet" };
            remove.Click += (_, _) => ChangeImaginaryPlanets(() => planets.Remove(planet));
            card.AddView(remove);
            form.AddView(card);
        }

        var add = new Button(this) { Text = "Add an imaginary planet" };
        add.Click += (_, _) => ChangeImaginaryPlanets(() => planets.Add(new ImaginaryPlanet()));
        form.AddView(add);
    }

    /// <summary>Saves what's on screen, applies the change, and rebuilds the form (so the Planet list picks it up too).</summary>
    private void ChangeImaginaryPlanets(Action change)
    {
        Persist();
        change();
        _settings.Save();
        Recreate();
    }

    // ---- editors -------------------------------------------------------------

    private View Editor(PropertyInfo property, object target)
    {
        var block = new LinearLayout(this) { Orientation = Orientation.Vertical };
        block.SetPadding(0, Px(10), 0, 0);

        string label = property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? property.Name;
        string? help = property.GetCustomAttribute<DescriptionAttribute>()?.Description;

        if (property.PropertyType == typeof(bool))
        {
            var toggle = new Switch(this) { Text = label, Checked = (bool)property.GetValue(target)! };
            block.AddView(toggle);
            _readers.Add(() => property.SetValue(target, toggle.Checked));
        }
        else
        {
            block.AddView(new TextView(this) { Text = label });

            if (property.PropertyType.IsEnum)
            {
                var names = Enum.GetNames(property.PropertyType);
                var spinner = PickList(label, names, Array.IndexOf(names, property.GetValue(target)!.ToString()));
                block.AddView(spinner);
                _readers.Add(() => property.SetValue(target,
                    Enum.Parse(property.PropertyType, names[Math.Max(0, spinner.SelectedItemPosition)])));
            }
            else if (property.PropertyType == typeof(string) &&
                     TypeDescriptor.GetProperties(target)[property.Name]?.Converter is { } converter &&
                     converter.GetStandardValuesSupported())
            {
                // Pick-list (e.g. Planet): choices come from the property's TypeConverter.
                var context = new InstanceContext(target);
                var values = converter.GetStandardValues(context)!.Cast<object>().Select(v => v.ToString()!).ToArray();
                // Shown with labels ("Kepler-16 b (circumbinary, gas giant)"); the plain name is what gets saved.
                var shown = converter is IDescribesStandardValues describer
                    ? values.Select(v => describer.Describe(context, v)).ToArray()
                    : values;
                // A saved name no longer in the catalog shows (and saves) the first entry rather than a stale value.
                int current = Array.FindIndex(values, v =>
                    string.Equals(v, (string?)property.GetValue(target), StringComparison.OrdinalIgnoreCase));
                var spinner = PickList(label, shown, current);
                block.AddView(spinner);
                _readers.Add(() =>
                {
                    if (values.Length > 0) property.SetValue(target, values[Math.Max(0, spinner.SelectedItemPosition)]);
                });
            }
            else if (property.Name == nameof(SaverSettings.TourListFile))
            {
                block.AddView(TourListPicker(property, target));
            }
            else if (property.PropertyType == typeof(string))
            {
                var text = new EditText(this) { Text = (string?)property.GetValue(target) };
                block.AddView(text);
                _readers.Add(() => property.SetValue(target, text.Text));
            }
            else if (property.PropertyType == typeof(double))
            {
                var number = new EditText(this)
                {
                    InputType = InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned,
                    Text = ((double)property.GetValue(target)!).ToString(CultureInfo.InvariantCulture),
                };
                block.AddView(number);
                _readers.Add(() =>
                {
                    if (double.TryParse(number.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                        property.SetValue(target, v);
                });
            }
        }

        if (help is not null)
        {
            block.AddView(Hint(help));
        }
        return block;
    }

    // ---- tour list file --------------------------------------------------------

    private const int PickTourList = 1;
    private TextView? _tourListName;
    private string _tourListPath = "";

    /// <summary>
    /// The tour list file: "Get from GitHub" (a list of the ready-made tours in the repository's tours folder;
    /// the chosen one is downloaded into the app's tours folder and kept), "Choose file" (the system file picker),
    /// and "Clear". A chosen file is copied into the app's own storage (tour-list.csv), because the screen saver and
    /// wallpaper can't open the picker's content:// link later. Choose it again after editing the original.
    /// </summary>
    private View TourListPicker(PropertyInfo property, object target)
    {
        _tourListPath = (string?)property.GetValue(target) ?? "";
        var column = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _tourListName = new TextView(this);
        ShowTourListName();
        column.AddView(_tourListName);

        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var github = new Button(this) { Text = "Get from GitHub" };
        github.Click += async (_, _) =>
        {
            github.Enabled = false;
            try { await PickOnlineTour(); }
            finally { github.Enabled = true; }
        };
        var choose = new Button(this) { Text = "Choose file" };
        choose.Click += (_, _) =>
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*"); // CSV files come with several MIME types (text/csv, text/comma-separated-values, ...)
            try { StartActivityForResult(intent, PickTourList); }
            catch (ActivityNotFoundException) { Toast.MakeText(this, "No file picker is available.", ToastLength.Long)!.Show(); }
        };
        var clear = new Button(this) { Text = "Clear" };
        clear.Click += (_, _) => { _tourListPath = ""; ShowTourListName(); };
        row.AddView(github);
        row.AddView(choose);
        row.AddView(clear);
        column.AddView(row);

        _readers.Add(() => property.SetValue(target, _tourListPath));
        return column;
    }

    /// <summary>Downloaded tours live here, one file per tour, so they can be picked again offline.</summary>
    private string OnlineTourFolder => System.IO.Path.Combine(FilesDir!.AbsolutePath, "tours");

    private void ShowTourListName()
    {
        string text;
        if (_tourListPath.Length == 0) text = "None: the tour visits the whole catalog.";
        else if (string.Equals(System.IO.Path.GetDirectoryName(_tourListPath), OnlineTourFolder, StringComparison.Ordinal))
            text = "Using: " + OnlineTours.TitleOf(System.IO.Path.GetFileName(_tourListPath));
        else text = "Using the chosen tour list.";
        _tourListName!.Text = text;
    }

    /// <summary>Lists the tours on GitHub (and any downloaded before), downloads the one tapped and uses it.</summary>
    private async Task PickOnlineTour()
    {
        Toast.MakeText(this, "Looking for tours on GitHub…", ToastLength.Short)!.Show();
        var (tours, error) = await OnlineTours.ListAsync(OnlineTourFolder);
        if (IsFinishing || IsDestroyed) return;
        if (tours.Count == 0)
        {
            new AlertDialog.Builder(this).SetTitle("Tours on GitHub")!
                .SetMessage(error ?? "There are no tours in the GitHub folder.")!
                .SetPositiveButton("OK", (_, _) => { })!.Show();
            return;
        }

        var titles = tours.Select(t => t.IsDownloaded ? t.Title + " (downloaded)" : t.Title).ToArray();
        int current = tours.ToList().FindIndex(t => t.LocalPath == _tourListPath);
        var chosen = new TaskCompletionSource<int>();
        var builder = new AlertDialog.Builder(this).SetTitle(error is null ? "Tours on GitHub" : "Downloaded tours (GitHub unreachable)")!
            .SetSingleChoiceItems(titles, current, (sender, e) => { chosen.TrySetResult(e.Which); (sender as IDialogInterface)?.Dismiss(); })!
            .SetNegativeButton("Cancel", (_, _) => chosen.TrySetResult(-1))!;
        var dialog = builder.Create()!;
        dialog.CancelEvent += (_, _) => chosen.TrySetResult(-1);
        dialog.Show();
        int which = await chosen.Task;
        if (which < 0 || IsFinishing || IsDestroyed) return;

        var tour = tours[which];
        string path;
        try
        {
            Toast.MakeText(this, $"Downloading {tour.Title}…", ToastLength.Short)!.Show();
            path = await OnlineTours.DownloadAsync(tour, OnlineTourFolder);
        }
        catch (Exception e) when (tour.LocalPath is not null)
        {
            // Offline but downloaded before: use the copy we have.
            Toast.MakeText(this, "Couldn't update it, so using the copy downloaded before: " + e.Message, ToastLength.Long)!.Show();
            path = tour.LocalPath;
        }
        catch (Exception e)
        {
            Toast.MakeText(this, $"Couldn't download {tour.Title}: {e.Message}", ToastLength.Long)!.Show();
            return;
        }
        if (IsFinishing || IsDestroyed) return;
        UseTourList(path, tour.Title);
    }

    /// <summary>Sets the tour list to <paramref name="path"/> and says how many planets it has and any problems.</summary>
    private void UseTourList(string path, string title)
    {
        var check = TourList.Load(path, CatalogLoader.LoadStars());
        _tourListPath = path;
        ShowTourListName();
        string message = $"{check.Planets.Count} planet{(check.Planets.Count == 1 ? "" : "s")} in the tour list.";
        if (check.Problems.Count > 0) message += $"\n\n{check.Problems.Count} problem(s):\n" + string.Join("\n", check.Problems.Take(10));
        new AlertDialog.Builder(this).SetTitle(title)!.SetMessage(message)!.SetPositiveButton("OK", (_, _) => { })!.Show();
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != PickTourList || resultCode != Result.Ok || data?.Data is not { } uri) return;
        try
        {
            var copy = System.IO.Path.Combine(FilesDir!.AbsolutePath, "tour-list.csv");
            using (var input = ContentResolver!.OpenInputStream(uri)!)
            using (var output = System.IO.File.Create(copy))
                input.CopyTo(output);
            UseTourList(copy, "Tour list");
        }
        catch (Exception e)
        {
            Toast.MakeText(this, "Couldn't read that file: " + e.Message, ToastLength.Long)!.Show();
        }
    }

    /// <summary>
    /// A drop-down that shows its current choice when closed and, when tapped, opens as a dialog with that choice
    /// ticked and scrolled into view. Used for every pick-list on the page (enums such as Milky Way style as well as
    /// the long Planet and Host star lists), so they all behave the same way.
    /// </summary>
    private Spinner PickList(string label, string[] shown, int current)
    {
        var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, shown);
        adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleListItemSingleChoice);
        var spinner = new Spinner(this, SpinnerMode.Dialog) { Adapter = adapter, Prompt = label };
        spinner.SetSelection(Math.Max(0, current), false);
        return spinner;
    }

    private TextView Hint(string text)
    {
        var hint = new TextView(this) { Text = text, Alpha = 0.7f };
        hint.SetTextSize(Android.Util.ComplexUnitType.Sp, 12);
        return hint;
    }

    private TextView Heading(string text, int sizeSp = 18)
    {
        var heading = new TextView(this) { Text = text };
        heading.SetTextSize(Android.Util.ComplexUnitType.Sp, sizeSp);
        heading.SetPadding(0, Px(24), 0, Px(4));
        return heading;
    }

    /// <summary>"1. Planet" → "Planet" (the number only orders the categories).</summary>
    private static string StripOrderPrefix(string category)
    {
        int dot = category.IndexOf(". ", StringComparison.Ordinal);
        return dot > 0 && category[..dot].All(char.IsDigit) ? category[(dot + 2)..] : category;
    }

    private int Px(int dp) => (int)(dp * _dp + 0.5f);
}

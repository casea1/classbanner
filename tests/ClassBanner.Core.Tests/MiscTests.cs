using ClassBanner.Core;

namespace ClassBanner.Core.Tests;

public class ClockTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 7, 13, 30, 5, TimeSpan.FromHours(-5));

    [Fact]
    public void Zulu_converts_to_utc_and_uses_Z()
    {
        Assert.Equal("071830Z OCT 26", BannerText.FormatClock(Now, "ddHHmm%TZI% MMM yy", useZulu: true, uppercase: true));
    }

    [Fact]
    public void Local_keeps_local_time_and_uses_L()
    {
        Assert.Equal("Wed 07-Oct-26 13:30L", BannerText.FormatClock(Now, "ddd dd-MMM-yy HH:mm%TZI%", useZulu: false, uppercase: false));
    }

    [Fact]
    public void Placeholder_is_case_insensitive_and_repeatable()
    {
        Assert.Equal("13L 30L", BannerText.FormatClock(Now, "HH%tzi% mm%TZI%", false, false));
    }

    [Fact]
    public void Invalid_format_falls_back_to_the_default_instead_of_showing_the_format()
    {
        var text = BannerText.FormatClock(Now, "HH:mm \\", useZulu: true, uppercase: false);
        Assert.Equal(BannerText.FormatClock(Now, BannerText.DefaultClockFormat, true, false), text);
    }

    [Fact]
    public void Single_letter_format_is_custom_not_standard()
    {
        Assert.Equal("7", BannerText.FormatClock(Now, "d", false, false));
    }
}

public class WindowRecoveryTests
{
    private static readonly ScreenRect Work = new(0, 0, 1920, 1040);
    private static readonly ScreenRect TopBanner = new(0, 0, 1920, 24);

    [Fact]
    public void Window_with_title_bar_under_banner_needs_recovery()
    {
        Assert.True(WindowRecovery.NeedsRecovery(new(100, 0, 900, 600), [Work], [TopBanner], 30));
    }

    [Fact]
    public void Normal_window_is_left_alone()
    {
        Assert.False(WindowRecovery.NeedsRecovery(new(100, 100, 900, 600), [Work], [TopBanner], 30));
    }

    [Fact]
    public void Off_screen_window_needs_recovery()
    {
        Assert.True(WindowRecovery.NeedsRecovery(new(5000, 100, 5800, 600), [Work], [TopBanner], 30));
    }

    [Fact]
    public void Cascade_steps_and_wraps_inside_the_work_area()
    {
        Assert.Equal((0, 0), WindowRecovery.Target(Work, 0, 30, true));
        Assert.Equal((60, 60), WindowRecovery.Target(Work, 2, 30, true));
        Assert.Equal((0, 0), WindowRecovery.Target(Work, 5, 30, false));
        var far = WindowRecovery.Target(Work, 1000, 30, true);
        Assert.InRange(far.X, 0, Work.Height / 2);
    }

    [Fact]
    public void Chooses_the_screen_the_window_overlaps_most()
    {
        var second = new ScreenRect(1920, 0, 3840, 1080);
        Assert.Equal(second, WindowRecovery.ChooseWorkArea(new(1800, 500, 2600, 900), [Work, second], Work));
        Assert.Equal(Work, WindowRecovery.ChooseWorkArea(new(9000, 0, 9100, 100), [Work, second], Work));
    }
}

public class CommandLineTests
{
    [Fact]
    public void No_arguments_runs_the_banner()
    {
        Assert.Equal(CommandKind.Run, CommandLine.Parse([]).Kind);
    }

    [Theory]
    [InlineData("banner")]
    [InlineData("run")]
    public void Banner_command_runs_the_banner_explicitly(string arg)
    {
        Assert.Equal(CommandKind.Run, CommandLine.Parse([arg]).Kind);
    }

    [Theory]
    [InlineData("/s", CommandKind.ScreenSaverShow)]
    [InlineData("/S", CommandKind.ScreenSaverShow)]
    [InlineData("/p:12345", CommandKind.ScreenSaverPreview)]
    [InlineData("/c", CommandKind.ScreenSaverConfigure)]
    public void Screen_saver_switches(string arg, CommandKind kind)
    {
        Assert.Equal(kind, CommandLine.Parse([arg]).Kind);
    }

    [Fact]
    public void Install_with_friendly_options()
    {
        var cmd = CommandLine.Parse(["install", "--level", "TS/SCI", "--clock", "on", "--zulu", "--logon-title", "Notice", "--set", "FontSize=12", "--no-start"]);

        Assert.Null(cmd.Error);
        Assert.Equal(CommandKind.Install, cmd.Kind);
        Assert.True(cmd.NoStart);

        var s = new BannerSettings();
        SettingKeys.ApplyAll(s, cmd.Settings);
        Assert.Equal(ClassificationLevel.TopSecretSci, s.Level);
        Assert.True(s.ClockEnabled);
        Assert.True(s.ClockUseZulu);
        Assert.Equal(12, s.FontSize);
        Assert.Equal("Notice", s.LogonNoticeTitle);
    }

    [Theory]
    [InlineData("install", "--level", "PURPLE")]
    [InlineData("install", "--set", "Bogus=1")]
    [InlineData("install", "--set", "noequals")]
    [InlineData("install", "--level")]
    [InlineData("install", "--frobnicate")]
    [InlineData("explode")]
    public void Bad_input_is_rejected_before_anything_changes(params string[] args)
    {
        var cmd = CommandLine.Parse(args);
        Assert.NotNull(cmd.Error);
        Assert.Equal(CommandKind.Help, cmd.Kind);
    }

    [Theory]
    [InlineData("/settings")]
    [InlineData("/start")]
    [InlineData("/cancel")]
    [InlineData("/p:abc")]
    public void Only_exact_screen_saver_switches_start_the_screen_saver(string arg)
    {
        Assert.False(CommandLine.Parse([arg]).Kind is CommandKind.ScreenSaverShow or CommandKind.ScreenSaverPreview or CommandKind.ScreenSaverConfigure);
    }

    [Fact]
    public void Screen_saver_preview_with_separate_window_handle()
    {
        Assert.Equal(CommandKind.ScreenSaverPreview, CommandLine.Parse(["/p", "123456"]).Kind);
    }

    [Fact]
    public void An_option_is_never_taken_as_the_previous_options_value()
    {
        var cmd = CommandLine.Parse(["config", "--caption", "--quiet"]);
        Assert.NotNull(cmd.Error);
        Assert.Contains("--caption", cmd.Error);
    }

    /// <summary>Issue #11: values may start with "--" when they aren't one of our options.</summary>
    [Theory]
    [InlineData("--logon-text", "-- Authorized use only --")]
    [InlineData("--caption", "--")]
    public void Values_starting_with_dashes_are_accepted(string option, string value)
    {
        var cmd = CommandLine.Parse(["config", option, value, "--quiet"]);
        Assert.Null(cmd.Error);
        Assert.Equal(value, Assert.Single(cmd.Settings).Value);
        Assert.True(cmd.Quiet);
    }

    [Fact]
    public void Option_equals_value_form()
    {
        var cmd = CommandLine.Parse(["config", "--caption=--quiet", "--level=S", "--logon-text=a=b"]);
        Assert.Null(cmd.Error);
        Assert.False(cmd.Quiet);
        Assert.Equal(["--quiet", "S", "a=b"], cmd.Settings.Select(s => s.Value));
    }

    [Fact]
    public void Flags_do_not_take_values()
    {
        Assert.NotNull(CommandLine.Parse(["uninstall", "--quiet=1"]).Error);
    }

    [Theory]
    [InlineData("FontSize=999")]
    [InlineData("ClockFormat=HH:mm \\")]
    public void Command_line_rejects_out_of_range_and_invalid_values(string pair)
    {
        Assert.NotNull(CommandLine.Parse(["config", "--set", pair]).Error);
    }

    [Fact]
    public void Empty_value_still_clears_the_caption()
    {
        var cmd = CommandLine.Parse(["config", "--caption", "", "--quiet"]);
        Assert.Null(cmd.Error);
        Assert.True(cmd.Quiet);
    }

    [Fact]
    public void Settings_only_allowed_for_install_and_config()
    {
        Assert.NotNull(CommandLine.Parse(["uninstall", "--level", "S"]).Error);
    }
}

public class ArgumentQuotingTests
{
    /// <summary>Reference splitter following the documented MSVC/CommandLineToArgvW rules.</summary>
    private static List<string> Split(string commandLine)
    {
        var args = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        var hasArg = false;
        for (var i = 0; i < commandLine.Length; i++)
        {
            var c = commandLine[i];
            if (c == '\\')
            {
                var n = 0;
                while (i < commandLine.Length && commandLine[i] == '\\') { n++; i++; }
                if (i < commandLine.Length && commandLine[i] == '"')
                {
                    current.Append('\\', n / 2);
                    if (n % 2 == 1) current.Append('"');
                    else { inQuotes = !inQuotes; }
                }
                else
                {
                    current.Append('\\', n);
                    i--;
                }
                hasArg = true;
            }
            else if (c == '"')
            {
                inQuotes = !inQuotes;
                hasArg = true;
            }
            else if (!inQuotes && (c == ' ' || c == '\t'))
            {
                if (hasArg) args.Add(current.ToString());
                current.Clear();
                hasArg = false;
            }
            else
            {
                current.Append(c);
                hasArg = true;
            }
        }
        if (hasArg) args.Add(current.ToString());
        return args;
    }

    [Theory]
    [InlineData("simple")]
    [InlineData("")]
    [InlineData("with space")]
    [InlineData("SECRET//NOFORN")]
    [InlineData("say \"hi\"")]
    [InlineData(@"C:\path with space\")]
    [InlineData(@"trailing\\")]
    [InlineData(@"a\\""b")]
    [InlineData("multi\r\nline notice")]
    [InlineData("LogonNoticeText=This system is approved for SECRET. \"Authorized\" use only.")]
    public void Quoted_arguments_round_trip(string value)
    {
        var args = new[] { "config", "--set", value, "--quiet" };
        Assert.Equal(args, Split(CommandLine.Join(args)));
    }

    [Fact]
    public void Settings_command_parses()
    {
        Assert.Equal(CommandKind.Settings, CommandLine.Parse(["settings"]).Kind);
    }
}

/// <summary>Issue #10: the marking is never cut off; the clock gives way.</summary>
public class CaptionLayoutTests
{
    [Fact]
    public void Centered_when_the_clock_fits_beside_it()
    {
        var p = CaptionLayout.Place(1920, 200, 0, 250, 8);
        Assert.Equal(new CaptionPlacement(0, 1920, false, true, 1), p);
    }

    [Fact]
    public void Moved_left_when_centering_would_hit_the_clock()
    {
        var p = CaptionLayout.Place(1024, 600, 0, 300, 8);
        Assert.True(p.ShowRight);
        Assert.Equal(1, p.Scale);
        Assert.Equal(8, p.Left);
        Assert.True(p.Right - p.Left >= 600);
        Assert.True(p.Right <= 1024 - 8 - 300);
    }

    [Fact]
    public void Clock_is_hidden_before_the_marking_is_shortened()
    {
        var p = CaptionLayout.Place(1024, 800, 0, 300, 8);
        Assert.False(p.ShowRight);
        Assert.Equal(1, p.Scale);
        Assert.Equal(new CaptionPlacement(0, 1024, false, false, 1), p);
    }

    [Fact]
    public void User_name_and_clock_both_shown_when_they_fit()
    {
        var p = CaptionLayout.Place(1920, 200, 150, 250, 8);
        Assert.Equal(new CaptionPlacement(0, 1920, true, true, 1), p);
    }

    [Fact]
    public void Marking_moves_right_of_a_long_user_name()
    {
        var p = CaptionLayout.Place(1024, 400, 350, 0, 8);
        Assert.True(p.ShowLeft);
        Assert.Equal(8 + 350 + 8, p.Left);
        Assert.True(p.Right - p.Left >= 400);
    }

    [Fact]
    public void Clock_gives_way_before_the_user_name()
    {
        var p = CaptionLayout.Place(1024, 500, 200, 300, 8);
        Assert.True(p.ShowLeft);
        Assert.False(p.ShowRight);
        Assert.Equal(1, p.Scale);
        Assert.Equal(new CaptionPlacement(0, 1024, true, false, 1), p); // still centered, clear of the name
    }

    [Fact]
    public void Both_side_items_hidden_before_the_marking_is_shortened()
    {
        var p = CaptionLayout.Place(1024, 900, 200, 300, 8);
        Assert.Equal(new CaptionPlacement(0, 1024, false, false, 1), p);
    }

    [Fact]
    public void Show_user_name_setting_round_trips()
    {
        var s = new BannerSettings();
        Assert.False(s.ShowUserName);
        Assert.True(SettingKeys.TryApply(s, "ShowUserName", "1"));
        Assert.True(s.ShowUserName);
    }

    [Fact]
    public void Marking_wider_than_the_screen_is_shrunk_not_truncated()
    {
        var p = CaptionLayout.Place(800, 1600, 0, 0, 8);
        Assert.False(p.ShowRight);
        Assert.InRange(p.Scale, 0.48, 0.5);
    }
}

public class FullScreenTests
{
    private static readonly ScreenRect Monitor = new(1920, 0, 3840, 1080);

    [Fact]
    public void Full_screen_remote_desktop_covers_its_monitor() =>
        Assert.True(FullScreen.Covers(new ScreenRect(1920, 0, 3840, 1080), Monitor, "TscShellContainerClass"));

    [Fact]
    public void Window_larger_than_the_monitor_still_counts() =>
        Assert.True(FullScreen.Covers(new ScreenRect(1912, -8, 3848, 1088), Monitor, "Chrome_WidgetWin_1"));

    [Fact]
    public void Maximized_window_inside_the_work_area_does_not() =>
        Assert.False(FullScreen.Covers(new ScreenRect(1920, 15, 3840, 1020), Monitor, "Notepad"));

    [Fact]
    public void Full_screen_on_another_monitor_does_not() =>
        Assert.False(FullScreen.Covers(new ScreenRect(0, 0, 1920, 1080), Monitor, "TscShellContainerClass"));

    [Theory]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    public void Desktop_is_not_a_full_screen_app(string className) =>
        Assert.False(FullScreen.Covers(new ScreenRect(0, 0, 3840, 1080), Monitor, className));

    private static TopWindow Win(nint h, ScreenRect r, uint pid, string cls = "App") => new(h, r, cls, pid);
    private static readonly ScreenRect Left = new(0, 0, 1920, 1080);

    [Fact]
    public void Full_screen_session_stays_in_front_when_a_window_on_the_other_monitor_is_clicked()
    {
        // Notepad on the left monitor is now active and frontmost, RDP is full screen on the right one.
        var windows = new[] { Win(1, new ScreenRect(100, 100, 900, 700), 10), Win(2, Monitor, 20, "TscShellContainerClass") };
        Assert.Equal((nint)2, FullScreen.FrontmostOn(Monitor, windows));
        Assert.Null(FullScreen.FrontmostOn(Left, windows));
    }

    [Fact]
    public void Connection_bar_of_the_same_app_does_not_count()
    {
        var windows = new[] { Win(3, new ScreenRect(2600, 0, 3100, 30), 20, "BBarWindowClass"), Win(2, Monitor, 20, "TscShellContainerClass") };
        Assert.Equal((nint)2, FullScreen.FrontmostOn(Monitor, windows));
    }

    [Fact]
    public void Another_apps_window_in_front_brings_the_banner_back()
    {
        var windows = new[] { Win(1, new ScreenRect(2000, 100, 2900, 700), 10), Win(2, Monitor, 20, "TscShellContainerClass") };
        Assert.Null(FullScreen.FrontmostOn(Monitor, windows));
    }

    [Fact]
    public void Window_maximized_on_the_other_monitor_that_reaches_across_the_edge_does_not_count()
    {
        // Notepad maximized on the left monitor: its frame reaches 8 px onto the right monitor, where RDP is full screen.
        var windows = new[] { Win(1, new ScreenRect(-8, -8, 1928, 1088), 10), Win(2, Monitor, 20, "TscShellContainerClass") };
        Assert.Equal((nint)2, FullScreen.FrontmostOn(Monitor, windows));
    }

    [Fact]
    public void Verdict_names_the_window_that_kept_the_banner_on_top()
    {
        var notepad = Win(1, new ScreenRect(2000, 100, 2900, 700), 10, "Notepad");
        var verdict = FullScreen.Judge(Monitor, [notepad, Win(2, Monitor, 20, "TscShellContainerClass")]);
        Assert.Null(verdict.Behind);
        Assert.Equal(notepad, verdict.InFront);
    }

    [Fact]
    public void Taskbar_in_front_is_ignored()
    {
        var windows = new[] { Win(9, new ScreenRect(1920, 1040, 3840, 1080), 5, "Shell_SecondaryTrayWnd"), Win(2, Monitor, 20) };
        Assert.Equal((nint)2, FullScreen.FrontmostOn(Monitor, windows));
    }

    [Fact]
    public void No_full_screen_window_means_topmost() =>
        Assert.Null(FullScreen.FrontmostOn(Monitor, [Win(1, new ScreenRect(2000, 15, 3840, 1020), 10)]));

    [Fact]
    public void Off_by_default() => Assert.False(new BannerSettings().StayAboveFullScreenApps);
}

public class WindowFitTests
{
    // 1920x1080 at 100%: banners 15 px top and bottom, taskbar 48 px.
    private static readonly ScreenRect Work = new(0, 15, 1920, 1080 - 15 - 48);

    [Fact]
    public void Window_that_fits_is_not_shrunk() => Assert.Equal(1, WindowFit.ScaleToFit(700, Work.Height));

    [Fact]
    public void Too_tall_window_is_shrunk_to_the_work_area() =>
        Assert.Equal(Work.Height / 1300.0, WindowFit.ScaleToFit(1300, Work.Height), 6);

    [Fact]
    public void Never_shrunk_below_half() => Assert.Equal(WindowFit.MinScale, WindowFit.ScaleToFit(5000, Work.Height));

    [Fact]
    public void Window_above_the_work_area_is_moved_below_the_top_banner()
    {
        var placed = WindowFit.MoveInside(new ScreenRect(600, -40, 1300, 900), Work);
        Assert.Equal(new ScreenRect(600, 15, 1300, 955), placed);
    }

    [Fact]
    public void Window_below_the_work_area_is_moved_above_the_bottom_banner()
    {
        var placed = WindowFit.MoveInside(new ScreenRect(600, 400, 1300, 1100), Work);
        Assert.Equal(Work.Bottom, placed.Bottom);
        Assert.Equal(700, placed.Height);
    }

    [Fact]
    public void Window_taller_than_the_work_area_keeps_its_title_bar_visible() =>
        Assert.Equal(Work.Top, WindowFit.MoveInside(new ScreenRect(0, -100, 700, 1200), Work).Top);

    [Fact]
    public void Window_inside_is_left_alone()
    {
        var r = new ScreenRect(600, 200, 1300, 800);
        Assert.Equal(r, WindowFit.MoveInside(r, Work));
    }
}

public class BannerCornersTests
{
    private static (string Left, string Right) Top(BannerSettings s) => BannerCorners.For(s, BannerEdge.Top, "12:00L", "jsmith", "PC-01");
    private static (string Left, string Right) Bottom(BannerSettings s) => BannerCorners.For(s, BannerEdge.Bottom, "12:00L", "jsmith", "PC-01");

    [Fact]
    public void Nothing_by_default() => Assert.Equal(("", ""), Top(new BannerSettings()));

    [Fact]
    public void Defaults_match_earlier_versions_clock_right_user_left()
    {
        var s = new BannerSettings { ClockEnabled = true, ShowUserName = true };
        Assert.Equal(("jsmith", "12:00L"), Top(s));
        Assert.Equal(("jsmith", "12:00L"), Bottom(s));
    }

    [Fact]
    public void Each_item_in_its_own_corner()
    {
        var s = new BannerSettings
        {
            ClockEnabled = true, ClockPosition = InfoPosition.TopLeft,
            ShowUserName = true, UserNamePosition = InfoPosition.TopRight,
            ShowComputerName = true, ComputerNamePosition = InfoPosition.BottomLeft,
        };
        Assert.Equal(("12:00L", "jsmith"), Top(s));
        Assert.Equal(("PC-01", ""), Bottom(s));
    }

    [Fact]
    public void Items_sharing_a_corner_are_joined_in_a_fixed_order()
    {
        var s = new BannerSettings
        {
            ClockEnabled = true, ClockPosition = InfoPosition.Right,
            ShowUserName = true, UserNamePosition = InfoPosition.Right,
            ShowComputerName = true, ComputerNamePosition = InfoPosition.Right,
        };
        Assert.Equal("PC-01" + BannerCorners.Separator + "jsmith" + BannerCorners.Separator + "12:00L", Top(s).Right);
    }

    [Fact]
    public void Corner_on_a_banner_that_is_not_shown_moves_to_the_one_that_is()
    {
        var s = new BannerSettings { Position = BannerPosition.Top, ShowComputerName = true, ComputerNamePosition = InfoPosition.BottomRight };
        Assert.Equal(("", "PC-01"), Top(s));
    }

    [Theory]
    [InlineData("TopLeft", InfoPosition.TopLeft)]
    [InlineData("bottomright", InfoPosition.BottomRight)]
    [InlineData("5", InfoPosition.Left)] // Group Policy stores the enum as a number
    public void Position_settings_parse(string value, InfoPosition expected)
    {
        var s = new BannerSettings();
        Assert.True(SettingKeys.TryApply(s, "ComputerNamePosition", value));
        Assert.Equal(expected, s.ComputerNamePosition);
    }

    [Fact]
    public void Unknown_position_is_rejected() => Assert.False(SettingKeys.TryApply(new BannerSettings(), "ClockPosition", "Middle"));
}

public class ExportCommandTests
{
    /// <summary>What the exported command produces on a fresh computer: its arguments parsed and applied to the defaults.</summary>
    private static BannerSettings RunOnFreshComputer(ExportedCommand exported)
    {
        var parsed = CommandLine.Parse(exported.Arguments.ToArray());
        Assert.Null(parsed.Error);
        Assert.Equal(CommandKind.Install, parsed.Kind);
        Assert.True(parsed.Reset && parsed.Quiet);
        var result = new BannerSettings();
        SettingKeys.ApplyAll(result, parsed.Settings);
        return result;
    }

    [Fact]
    public void Round_trips_the_requested_layout()
    {
        var s = new BannerSettings
        {
            Level = ClassificationLevel.Secret,
            ShowUserName = true, UserNamePosition = InfoPosition.TopLeft,
            ClockEnabled = true, ClockPosition = InfoPosition.TopRight,
            ShowComputerName = true, ComputerNamePosition = InfoPosition.BottomLeft,
            StayAboveFullScreenApps = true,
        };
        var exported = ExportCommand.Build(s)!;
        Assert.StartsWith("start /wait ClassBanner.exe install --level Secret --reset --quiet", exported.Command);
        Assert.Contains("--set UserNamePosition=TopLeft", exported.Command);
        Assert.Contains("--set StayAboveFullScreenApps=1", exported.Command);
        Assert.DoesNotContain("FontSize", exported.Command); // defaults are left out
        Assert.Equal(SettingsSerializer.Serialize(s), SettingsSerializer.Serialize(RunOnFreshComputer(exported)));
    }

    [Fact]
    public void Text_values_are_quoted_and_round_trip()
    {
        var s = new BannerSettings
        {
            Level = ClassificationLevel.TopSecretSci,
            Caption = "TOP SECRET//SCI//NOFORN",
            ClockEnabled = true,
            ClockFormat = "ddHHmm%TZI% MMM yy",
            LogonNoticeTitle = "TS/SCI SYSTEM",
            LogonNoticeText = "Authorized use only & monitored.",
            BackColor = "#123456",
        };
        var exported = ExportCommand.Build(s)!;
        Assert.Contains("--caption \"TOP SECRET//SCI//NOFORN\"", exported.Command);
        Assert.Contains("--set \"ClockFormat=ddHHmm%TZI% MMM yy\"", exported.Command);
        Assert.Contains("\"Authorized use only & monitored.\"", exported.Command);
        Assert.Contains(exported.Notes, n => n.Contains("%%"));
        Assert.Equal(SettingsSerializer.Serialize(s), SettingsSerializer.Serialize(RunOnFreshComputer(exported)));
    }

    [Fact]
    public void Multi_line_notice_is_put_on_one_line_with_a_note()
    {
        var s = new BannerSettings { Level = ClassificationLevel.Secret, LogonNoticeTitle = "Notice", LogonNoticeText = "Line one\r\nLine two" };
        var exported = ExportCommand.Build(s)!;
        Assert.Contains("\"Line one Line two\"", exported.Command);
        Assert.Contains(exported.Notes, n => n.Contains("line breaks"));
    }

    [Fact]
    public void No_level_no_command() => Assert.Null(ExportCommand.Build(new BannerSettings()));

    [Fact]
    public void Reset_is_only_for_install_and_config()
    {
        Assert.True(CommandLine.Parse(["config", "--reset", "--level", "S"]).Reset);
        Assert.NotNull(CommandLine.Parse(["uninstall", "--reset"]).Error);
        Assert.Equal(CommandKind.Export, CommandLine.Parse(["export"]).Kind);
    }
}

public class TransientUiTests
{
    private static readonly ScreenRect Monitor = new(0, 0, 1920, 1080);
    // The bottom banner, sitting above a 48 px taskbar.
    private static readonly ScreenRect Bottom = new(0, 1017, 1920, 1032);

    [Theory]
    [InlineData("#32768")]                  // Windows 10 taskbar menu
    [InlineData("Xaml_WindowedPopupClass")] // Windows 11 taskbar menu
    [InlineData("Windows.UI.Core.CoreWindow")]
    public void Taskbar_menu_over_the_bottom_banner_keeps_it_from_being_raised(string className) =>
        Assert.True(TransientUi.IsOver(Bottom, Monitor, [new WindowAbove(new ScreenRect(900, 930, 1150, 1032), className, true)]));

    [Fact]
    public void A_menu_elsewhere_on_the_screen_does_not_count() =>
        Assert.False(TransientUi.IsOver(Bottom, Monitor, [new WindowAbove(new ScreenRect(100, 100, 300, 400), "#32768", true)]));

    [Fact]
    public void Another_apps_small_captionless_popup_counts() =>
        Assert.True(TransientUi.IsOver(Bottom, Monitor, [new WindowAbove(new ScreenRect(1500, 800, 1800, 1030), "Chrome_WidgetWin_1", true)]));

    [Fact]
    public void A_captionless_full_screen_window_is_not_a_menu() =>
        Assert.False(TransientUi.IsOver(Bottom, Monitor, [new WindowAbove(Monitor, "Chrome_WidgetWin_1", true)]));

    [Fact]
    public void An_ordinary_always_on_top_window_is_not_a_menu() =>
        Assert.False(TransientUi.IsOver(Bottom, Monitor, [new WindowAbove(new ScreenRect(1500, 800, 1800, 1030), "Notepad", false)]));
}

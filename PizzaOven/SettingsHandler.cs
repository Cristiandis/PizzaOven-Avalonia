using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using PizzaOven.UI;

namespace PizzaOven;

public partial class MainWindow
{
    private static readonly string[] themebrushes = { "Primary", "Secondary", "Inner", "Loading", "Text" };
    private static readonly string[] themeimageExtensions = { ".png", ".jpg", ".jpeg", ".bmp" };
    private static readonly string[] transparentboxes = { "Logger", "ModDescription", "ModGrid" };
    private readonly Dictionary<string, string> defaultBrushHexes = new();

    private PLUSRonnieAnimate _settingAnimator;

    private static string CustomAssetsFolder =>
        Path.Combine(Global.assemblyLocation, "CustomAssets");

    private void HandlePLUStoggle(string section, string key, bool defaultValue, string toggleName)
    {
        var enabled = PLUSSavesystem.toggle_ini_bool(section, key, defaultValue);
        InitPLUSToggle(toggleName, enabled);
    }

    public void InitPLUSToggle(string name, bool enabled)
    {
        try
        {
            Button? button = null;
            var OnText = "";
            var OffText = "";

            switch (name)
            {
                case "Mute":
                    PLUSMUSIC.MuteEnabled = enabled;
                    PLUSMUSIC.ApplyCurrentVolume(true);
                    button = MuteButton;
                    OnText = "Disable Mute? [IT'S ON]";
                    OffText = "Enable Mute? [IT'S OFF]";
                    break;
                case "UnfocusedMute":
                    PLUSMUSIC.UnfocusedMuteEnabled = enabled;
                    PLUSMUSIC.ApplyCurrentVolume(true);
                    button = UnfocusedMuteButton;
                    OnText = "Disable Unfocused Mute? [IT'S ON]";
                    OffText = "Enable Unfocused Mute? [IT'S OFF]";
                    break;
                case "RPC":
                    try
                    {
                        if (enabled) POPRESENCE.Initialize();
                        else POPRESENCE.Shutdown();
                    }
                    catch
                    {
                    }

                    button = RPCtoggle;
                    OnText = "Enable RPC? [IT'S ON]";
                    OffText = "Disable RPC? [IT'S OFF]";
                    break;
                case "Debug":
                    button = DebugToggle;
                    OnText = "Enable Debug? [IT'S ON]";
                    OffText = "Disable Debug? [IT'S OFF]";
                    break;
                case "ModUpdater":
                    button = MODUPDATERtoggle;
                    OnText = "Disable Check for Mod Updates? [IT'S ON]";
                    OffText = "Enable Check for Mod Updates? [IT'S OFF]";
                    break;
                case "POLanguage":
                    if (!enabled && Global.config.ModsFolder != null)
                    {
                        var langPath = Path.Combine(Global.config.ModsFolder, "lang");
                        var extensions = new[] { ".po", ".custompo", ".downgradepo" };
                        if (Directory.Exists(langPath))
                            foreach (var file in Directory.GetFiles(langPath, "*.*", SearchOption.AllDirectories)
                                         .Where(f => extensions.Contains(Path.GetExtension(f))))
                                try
                                {
                                    File.Delete(file);
                                }
                                catch
                                {
                                }
                    }

                    button = POLanguage;
                    OnText = "Do not Apply to Language Files? [IT'S ON]";
                    OffText = "Do Apply to Language Files? [IT'S OFF]";
                    break;
                case "Startup":
                    button = StartupToggle;
                    OnText = "Do not open on Startup? [IT'S ON]";
                    OffText = "Do open on Startup? [IT'S OFF]";
                    break;
                case "SteamLaunch":
                    if (OperatingSystem.IsLinux())
                    {
                        SteamToggle.IsEnabled = true;
                        SteamToggleText.Text = enabled ? "Launch via Steam [ON]" : "Launch via Wine [ON]";
                        return;
                    }

                    SteamToggleText.Text = enabled ? "Launch via Steam [ON]" : "Launch via Steam [OFF]";
                    return;
            }

            if (button != null)
            {
                var text = enabled ? OnText : OffText;
                Dispatcher.UIThread.Post(() =>
                {
                    if (button == RPCtoggle)
                        RpcToggleText.Text = text;
                    else
                        button.Content = text;
                }, DispatcherPriority.Loaded);
            }
        }
        catch
        {
        }
    }

    #region Tutorial

    private void ReplayTutorial_Click(object sender, RoutedEventArgs e)
    {
        _ = PLUSTutorial.ReplayTutorial(this);
    }

    #endregion

    #region Links

    private void OpenLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var url = btn.Name switch
        {
            "OpenSuggestForm" =>
                "https://github.com/Cristiandis/PizzaOven-Avalonia/issues/new?template=feature_request.md",
            "BugReport" => "https://github.com/Cristiandis/PizzaOven-Avalonia/issues/new?template=bug_report.md",
            "OpenDiscord" => "https://discord.gg/snv7CrRQzx",
            _ => null
        };
        if (url != null)
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
    }

    #endregion

    #region Settings Navigation

    private readonly Dictionary<string, StackPanel> _settingsPanels = new();

    private void InitSettingsPanels()
    {
        _settingsPanels["NavTutorial"] = PanelTutorial;
        _settingsPanels["NavLinks"] = PanelLinks;
        _settingsPanels["NavAppSettings"] = PanelAppSettings;
        _settingsPanels["NavLaunchSettings"] = PanelLaunchSettings;
        _settingsPanels["NavModSettings"] = PanelModSettings;
        _settingsPanels["NavGMLoader"] = PanelGMLoader;
        _settingsPanels["NavCustomizaton"] = PanelCustomization;
        _settingsPanels["NavCredits"] = PanelCredits;
    }

    private void SettingsNav_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsPanels.Count == 0) InitSettingsPanels();
        if (sender is not Button btn) return;
        foreach (var panel in _settingsPanels.Values)
            panel.IsVisible = false;
        if (_settingsPanels.TryGetValue(btn.Name ?? "", out var target))
            target.IsVisible = true;
    }

    private void SettingsNavButton_PointerEntered(object sender, PointerEventArgs e)
    {
        if (sender is not Button btn) return;

        var messages = new Dictionary<string, string>
        {
            ["NavTutorial"] = "You can use this to replay my tutorial",
            ["NavLinks"] =
                "Wanna suggest something? there's a form in there where you can suggest features, maybe join our discord or check out other social links",
            ["NavAppSettings"] =
                "Settings mainly to do with the application such as display on discord so people can see my cute little face on it or startup on opening your device",
            ["NavLaunchSettings"] =
                "Settings mainly to do with the launch like applying downgrades or customising what happens on launch",
            ["NavModSettings"] =
                "Settings mainly to do with mods such as PO. Files, Adding folder to categorise your mods or saving current Pizza Tower folder as mod",
            ["NavCustomizaton"] = "Settings mainly to do with the looks of the app or the sounds of the app",
            ["NavGMLoader"] =
                "Settings to mainly convert your xdelta mods into GMLoader mods(recommended for mods that have smaller additions)",
            ["NavCredits"] = "Contributions to PizzaOven+ and the original PizzaOven too"
        };

        if (btn.Name == null || !messages.TryGetValue(btn.Name, out var message)) return;

        if (Global.ronnietutorial && PLUSTutorial.RonnieVariables.RonnieExplainSettings != 1)
        {
            if (PLUSTutorial.RonnieVariables.RonnieExplainSettings == 0)
                PLUSTutorial.RonnieVariables.RonnieExplainSettings = 1;
            return;
        }

        if (Global.ronnietutorial && tutorialanimator != null)
        {
            tutorialanimator.DestroyTextbox(PLUSTutorial.RonnieVariables.publictextbox);
            PLUSTutorial.RonnieVariables.publictextbox = tutorialanimator.MakeTextbox(
                tutorialanimator.GetX() + 110, tutorialanimator.GetY() + 25, message);
            _settingAnimator?.Destroy();
            _settingAnimator = null;
            return;
        }

        _settingAnimator?.Destroy();
        _settingAnimator = new PLUSRonnieAnimate();
        var ronnieX = Bounds.Width - 500;
        var ronnieY = Bounds.Height - 250;
        _settingAnimator.Initialize(this, ronnieX, ronnieY);
        _settingAnimator.SetExpression(btn.Name == "NavTutorial" ? "happy" : "thinking");
        _settingAnimator.MakeTextbox(
            _settingAnimator.GetX() + 110,
            _settingAnimator.GetY() + 25,
            message);
    }

    private void SettingsNavButton_PointerExited(object sender, PointerEventArgs e)
    {
        if (Global.ronnietutorial && tutorialanimator != null)
        {
            tutorialanimator.DestroyTextbox(PLUSTutorial.RonnieVariables.publictextbox);
            PLUSTutorial.RonnieVariables.publictextbox = 0;
            return;
        }

        _settingAnimator?.Destroy();
        _settingAnimator = null;
    }

    public void InitToggles()
    {
        InitPLUSToggle("RPC", PLUSSavesystem.read_ini_bool("Discord", "RPC", true));
        InitPLUSToggle("ModUpdater", PLUSSavesystem.read_ini_bool("LowEnd", "ModUpdate", true));
        InitPLUSToggle("Debug", PLUSSavesystem.read_ini_bool("Launch", "Debug", false));
        InitPLUSToggle("POLanguage", PLUSSavesystem.read_ini_bool("Files", "POLanguage", true));
        InitPLUSToggle("Mute", PLUSMUSIC.MuteEnabled);
        InitPLUSToggle("UnfocusedMute", PLUSMUSIC.UnfocusedMuteEnabled);
        InitPLUSToggle("SteamLaunch", PLUSSavesystem.read_ini_bool("Launch", "Steam", false));

        if (double.TryParse(PLUSSavesystem.read_ini("Audio", "SoundVolume", "100"), out var vol))
            if (SoundVolume != null)
                SoundVolume.Value = vol;

        if (StartupToggle != null)
            StartupToggle.Content = AutostartManager.IsEnabled()
                ? "Do not open on Startup? [IT'S ON]"
                : "Do open on Startup? [IT'S OFF]";
    }

    #endregion

    #region App Settings

    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        var enabled = !AutostartManager.IsEnabled();
        AutostartManager.SetAutostart(enabled);
        StartupToggle.Content = enabled ? "Do not open on Startup? [IT'S ON]" : "Do open on Startup? [IT'S OFF]";
    }

    private void RPCToggle_Click(object sender, RoutedEventArgs e)
    {
        HandlePLUStoggle("Discord", "RPC", true, "RPC");
    }

    private void ModUpdaterToggle_Click(object sender, RoutedEventArgs e)
    {
        HandlePLUStoggle("LowEnd", "ModUpdate", true, "ModUpdater");
    }

    #endregion

    #region Launch Settings

    private void DowngradeDownload_Click(object sender, RoutedEventArgs e)
    {
        PLUSDepotDownloader.DowngradeDownload(this);
    }

    private void OpenPTFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Global.config.ModsFolder != null && Directory.Exists(Global.config.ModsFolder))
            Process.Start(new ProcessStartInfo { FileName = Global.config.ModsFolder, UseShellExecute = true });
        else
            Global.logger.WriteLine("Game folder not set. Please run Setup first.", LoggerType.Warning);
    }

    private async void ChooseNewPTFolder_Click(object sender, RoutedEventArgs e) => await ChooseNewPTFolderAsync();

    private async Task ChooseNewPTFolderAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select PizzaTower.exe from your Steam install folder",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("PizzaTower.exe") { Patterns = new[] { "PizzaTower.exe" } }
            }
        });
        if (files.Count == 0) return;
        var path = files[0].Path.LocalPath;
        if (!Path.GetFileName(path).Equals("PizzaTower.exe", StringComparison.OrdinalIgnoreCase))
        {
            Global.logger.WriteLine("PizzaTower.exe not found at selected path.", LoggerType.Error);
            return;
        }

        Global.config.ModsFolder = Path.GetDirectoryName(path);
        Global.config.Launcher = path;
        Global.UpdateConfig();
        Global.logger.WriteLine($"Pizza Tower folder set to: {Global.config.ModsFolder}", LoggerType.Info);
    }

    private void DebugToggle_Click(object sender, RoutedEventArgs e)
    {
        HandlePLUStoggle("Launch", "Debug", false, "Debug");
    }

    private async void SteamToggle_Click(object sender, RoutedEventArgs e) => await SteamToggleAsync();

    private async Task SteamToggleAsync()
    {
        if (OperatingSystem.IsLinux())
        {
            var currentlyEnabled = PLUSSavesystem.read_ini_bool("Launch", "Steam", false);
            // Show warning when turning Steam OFF (switching to Wine)
            if (currentlyEnabled)
            {
                var box = MessageBoxManager.GetMessageBoxStandard(
                    "Switch to Wine?",
                    "Disabling Steam launch will run Pizza Tower through Wine.\n" +
                    "This only works if you have a non-Steam copy of Pizza Tower.",
                    MsBox.Avalonia.Enums.ButtonEnum.YesNo,
                    MsBox.Avalonia.Enums.Icon.Warning);
                var result = await box.ShowWindowDialogAsync(this);
                if (result != MsBox.Avalonia.Enums.ButtonResult.Yes) return;
            }
            var enabled = PLUSSavesystem.toggle_ini_bool("Launch", "Steam", false);
            SteamToggleText.Text = enabled ? "Launch via Steam [ON]" : "Launch via Wine [ON]";
            return;
        }
        var steamEnabled = PLUSSavesystem.toggle_ini_bool("Launch", "Steam", false);
        SteamToggleText.Text = steamEnabled ? "Launch via Steam [ON]" : "Launch via Steam [OFF]";
    }

    #endregion

    #region Mod Settings

    private void CleanPOFiles_Click(object sender, RoutedEventArgs e)
    {
        if (Global.config.ModsFolder == null) return;
        foreach (var file in Directory.GetFiles(Global.config.ModsFolder, "*.po", SearchOption.AllDirectories))
            try
            {
                File.Delete(file);
            }
            catch
            {
            }

        Global.logger.WriteLine("Cleaned all .po files from game folder.", LoggerType.Info);
    }

    private void POLanguage_Click(object sender, RoutedEventArgs e)
    {
        HandlePLUStoggle("Files", "POLanguage", true, "POLanguage");
    }

    private async void MakeDataWinPO_Click(object sender, RoutedEventArgs e) => await MakeDataWinPOAsync();

    private async Task MakeDataWinPOAsync()
    {
        if (Global.config.ModsFolder == null) return;
        var dataWin = Path.Combine(Global.config.ModsFolder, "data.win");
        var dataWinPO = Path.Combine(Global.config.ModsFolder, "data.win.po");
        if (!File.Exists(dataWin))
        {
            Global.logger.WriteLine("data.win not found in game folder.", LoggerType.Warning);
            return;
        }

        if (File.Exists(dataWinPO))
        {
            var overwrite = await ShowConfirmDialog("data.win.po already exists. Overwrite it?");
            if (!overwrite) return;
        }

        File.Copy(dataWin, dataWinPO, true);
        Global.logger.WriteLine("Created/overwritten data.win.po from current data.win.", LoggerType.Info);
    }

    private void AssignFolder_Click(object sender, RoutedEventArgs e)
    {
        var selectedMods = ModGrid.SelectedItems.OfType<Mod>().ToArray();
        ModsWatcher.EnableRaisingEvents = false;
        foreach (var row in selectedMods)
        {
            var fw = new PLUSFolderwindow(row.name, true);
            fw.ShowDialog(this);
        }

        ModsWatcher.EnableRaisingEvents = true;
        PLUSRefreshFolders();
    }

    private void ModFolderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded()) Refresh();
    }

    private async void DeleteModFolder_Click(object? sender, RoutedEventArgs e) => await DeleteModFolderAsync(sender, e);

    private async Task DeleteModFolderAsync(object? sender, RoutedEventArgs e)
    {
        var selectedItem = ModFolderCombo.SelectedItem is ComboBoxItem cbi
            ? cbi.Content?.ToString()
            : ModFolderCombo.SelectedItem?.ToString();

        if (selectedItem == "All")
        {
            var allBox = MessageBoxManager.GetMessageBoxStandard(
                "Confirm Delete",
                "Do you want to delete ALL folders?",
                ButtonEnum.YesNo,
                MsBox.Avalonia.Enums.Icon.Question);

            var allResult = await allBox.ShowWindowDialogAsync(this);

            if (allResult == ButtonResult.No)
                return;

            PLUSSavesystem.delete_ini_section("Folder");
            PLUSRefreshFolders();
            return;
        }

        var box = MessageBoxManager.GetMessageBoxStandard(
            "Confirm Delete",
            "Do you want to delete this folder?",
            ButtonEnum.YesNo,
            MsBox.Avalonia.Enums.Icon.Question);

        var result = await box.ShowWindowDialogAsync(this);

        if (result == ButtonResult.No)
            return;

        var saves = PLUSSavesystem.read_ini_section("Folder");
        for (var i = 0; i < saves.GetLength(0); i++)
            if (saves[i, 0] == selectedItem)
                PLUSSavesystem.delete_ini_value("Folder", saves[i, 0]);

        ModFolderCombo.SelectedItem = "All";
        PLUSRefreshFolders();
    }

    private void PLUSRefreshFolders()
    {
        var current = ModFolderCombo.SelectedItem as string;
        ModFolderCombo.Items.Clear();
        ModFolderCombo.Items.Add("All");

        var section = PLUSSavesystem.read_ini_section("Folder");
        if (section != null)
        {
            var folders = new HashSet<string>();
            for (var i = 0; i < section.GetLength(0); i++)
                if (!string.IsNullOrEmpty(section[i, 1]))
                    folders.Add(section[i, 1]);
            foreach (var f in folders)
                ModFolderCombo.Items.Add(f);
        }

        ModFolderCombo.SelectedItem = current ?? "All";
        if (ModFolderCombo.SelectedItem == null)
            ModFolderCombo.SelectedIndex = 0;
    }

    private async void SavePTFolderMod_Click(object sender, RoutedEventArgs e) => await SavePTFolderModAsync();

    private async Task SavePTFolderModAsync()
    {
        if (Global.config.ModsFolder == null) return;

        var includedFiles = new Dictionary<string, bool>
        {
            { "Data.win", true },
            { "Language Files", false },
            { "Banks", false },
            { "DLLs", false },
            { "Credits", false }
        };

        var nameBox = new TextBox
        {
            Height = 30, Margin = new Thickness(0, 0, 0, 10),
            Text = "Enter Mod Name...",
            Background = Application.Current?.Resources["PrimaryBrush"] as IBrush,
            Foreground = Application.Current?.Resources["TextBrush"] as IBrush
        };

        var panel = new StackPanel { Margin = new Thickness(10) };
        panel.Children.Add(nameBox);

        foreach (var kvp in includedFiles)
        {
            var key = kvp.Key;
            var cb = new CheckBox
            {
                Content = key,
                IsChecked = kvp.Value,
                IsEnabled = key != "Data.win",
                Foreground = Application.Current?.Resources["TextBrush"] as IBrush,
                Margin = new Thickness(0, 5, 0, 5)
            };
            cb.IsCheckedChanged += (s, ev) => includedFiles[key] = cb.IsChecked == true;
            panel.Children.Add(cb);
        }

        var errorText = new TextBlock { Foreground = Brushes.Red, Margin = new Thickness(0, 10, 0, 0) };
        panel.Children.Add(errorText);

        var ok = new Button
        {
            Content = "OK", Height = 30, Margin = new Thickness(0, 10, 0, 0),
            Background = Application.Current?.Resources["PrimaryBrush"] as IBrush,
            Foreground = Application.Current?.Resources["TextBrush"] as IBrush
        };
        panel.Children.Add(ok);

        var win = new Window
        {
            Title = "Create Mod", Width = 320, Height = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Application.Current?.Resources["PrimaryBrush"] as IBrush,
            Content = panel
        };

        ok.Click += (s, ev) =>
        {
            var modName = nameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(modName) || modName == "Enter Mod Name...")
            {
                errorText.Text = "Mod name is required.";
                return;
            }

            var path = Path.Combine(Global.assemblyLocation, "Mods", modName);
            if (Directory.Exists(path))
            {
                errorText.Text = "Mod folder already exists.";
                return;
            }

            Directory.CreateDirectory(path);
            win.Close();

            if (includedFiles["Data.win"])
                File.Copy(Path.Combine(Global.config.ModsFolder, "data.win"),
                    Path.Combine(path, "data.win"), true);

            if (includedFiles["Language Files"])
            {
                var src = Path.Combine(Global.config.ModsFolder, "lang");
                var dst = Path.Combine(path, "lang");
                if (Directory.Exists(src))
                    foreach (var file in Directory.GetFiles(src, "*.*", SearchOption.AllDirectories))
                    {
                        var dest = file.Replace(src, dst);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        File.Copy(file, dest, true);
                    }
            }

            if (includedFiles["Banks"])
            {
                var src = Path.Combine(Global.config.ModsFolder, "sound", "Desktop");
                var dst = Path.Combine(path, "sound", "Desktop");
                if (Directory.Exists(src))
                    foreach (var file in Directory.GetFiles(src, "*.*", SearchOption.AllDirectories))
                    {
                        var dest = file.Replace(src, dst);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        File.Copy(file, dest, true);
                    }
            }

            if (includedFiles["DLLs"])
                foreach (var file in Directory.GetFiles(Global.config.ModsFolder, "*.dll",
                             SearchOption.TopDirectoryOnly))
                    File.Copy(file, Path.Combine(path, Path.GetFileName(file)), true);

            if (includedFiles["Credits"])
                foreach (var file in Directory.GetFiles(Global.config.ModsFolder, "*credits*.txt",
                             SearchOption.AllDirectories))
                {
                    var rel = file.Replace(Global.config.ModsFolder, "");
                    var dest = path + rel;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(file, dest, true);
                }

            Global.logger.WriteLine($"Saved Pizza Tower folder as mod: {modName}", LoggerType.Info);
            Refresh();
        };

        await win.ShowDialog(this);
    }

    #endregion

    #region GMLoader Settings

    private async void ConvertToGMLoader_Click(object sender, RoutedEventArgs e) => await ConvertToGMLoaderAsync();

    private async Task ConvertToGMLoaderAsync()
    {
        var gmLoaderFolder = Path.Combine(Global.appLocation, "GMLOADER-windows");
        var gmLoaderExe = Path.Combine(gmLoaderFolder, "GMLoader.exe");

        if (!File.Exists(gmLoaderExe))
        {
            Global.logger.WriteLine("GMLoader runtime not found. Cannot convert.", LoggerType.Error);
            return;
        }

        foreach (var proc in Process.GetProcessesByName("GMLoader"))
            try
            {
                proc.Kill();
                proc.WaitForExit();
            }
            catch
            {
            }

        string[] toDelete =
        {
            Path.Combine(gmLoaderFolder, "Export"),
            Path.Combine(gmLoaderFolder, "vanilla_export"),
            Path.Combine(gmLoaderFolder, "modded_export"),
            Path.Combine(gmLoaderFolder, "converted_output"),
            Path.Combine(gmLoaderFolder, "vanilla.win"),
            Path.Combine(gmLoaderFolder, "modded.win"),
            Path.Combine(gmLoaderFolder, "modded.xdelta")
        };
        foreach (var path in toDelete)
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            if (File.Exists(path)) File.Delete(path);
        }

        Global.logger.WriteLine("Please select the base data.win, then the modded file (.xdelta or .win).",
            LoggerType.Info);

        var sourceFiles = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select base data.win",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("data.win") { Patterns = new[] { "*.win" } } }
        });
        if (sourceFiles.Count == 0)
        {
            Global.logger.WriteLine("No source file selected.", LoggerType.Error);
            return;
        }

        var source = sourceFiles[0].Path.LocalPath;

        var moddedFiles = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select modded file (.xdelta or .win)",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Modded") { Patterns = new[] { "*.xdelta", "*.win" } } }
        });
        if (moddedFiles.Count == 0)
        {
            Global.logger.WriteLine("No modded file selected.", LoggerType.Error);
            return;
        }

        var modded = moddedFiles[0].Path.LocalPath;

        var vanillaWin = Path.Combine(gmLoaderFolder, "vanilla.win");
        var moddedDest = Path.Combine(gmLoaderFolder, $"modded{Path.GetExtension(modded)}");
        File.Copy(source, vanillaWin, true);
        File.Copy(modded, moddedDest, true);

        if (Path.GetExtension(modded).Equals(".xdelta", StringComparison.OrdinalIgnoreCase))
        {
            var xdelta = Path.Combine(Global.appLocation, "Dependencies",
                OperatingSystem.IsWindows() ? "xdelta.exe" : "xdelta3");
            var moddedWin = Path.Combine(gmLoaderFolder, "modded.win");
            try
            {
                Global.logger.WriteLine("Patching xdelta to produce modded.win...", LoggerType.Info);
                ModLoader.PathFixPatch(vanillaWin, moddedDest, moddedWin + ".temp", xdelta);
                File.Move(moddedWin + ".temp", moddedWin, true);
                File.Delete(moddedDest);
            }
            catch
            {
                Global.logger.WriteLine("Failed to apply xdelta patch.", LoggerType.Error);
                File.Delete(vanillaWin);
                File.Delete(moddedDest);
                return;
            }
        }

        Global.logger.WriteLine("Running GMLoader -convert... this may take a while.", LoggerType.Info);

        var convertedOutput = Path.Combine(gmLoaderFolder, "converted_output");
        string[] gmLoaderFolders = { "audio", "code", "lib", "csx", "room", "shader", "texture", "xdelta" };

        var startInfo = new ProcessStartInfo
        {
            FileName = gmLoaderExe,
            Arguments = "-convert",
            WorkingDirectory = gmLoaderFolder,
            UseShellExecute = false,
            CreateNoWindow = false
        };

        var success = await Task.Run(() =>
        {
            using var process = Process.Start(startInfo)!;
            while (!process.HasExited)
            {
                if (Directory.Exists(convertedOutput))
                {
                    var hasFolders = gmLoaderFolders.Any(f => Directory.Exists(Path.Combine(convertedOutput, f)));
                    var nonEmpty = Directory.GetDirectories(convertedOutput)
                        .All(d => Directory.EnumerateFileSystemEntries(d).Any());
                    if (hasFolders && nonEmpty)
                    {
                        Thread.Sleep(1000);
                        try
                        {
                            process.Kill();
                        }
                        catch
                        {
                        }

                        return true;
                    }
                }

                Thread.Sleep(1000);
            }

            return false;
        });

        if (!success)
        {
            Global.logger.WriteLine("GMLoader exited before producing output.", LoggerType.Error);
            return;
        }

        var modName = Path.GetFileNameWithoutExtension(modded);
        var basePath = Path.Combine(Global.assemblyLocation, "Mods", $"{modName} - GMLoader");
        var finalPath = basePath;
        var i = 1;
        while (Directory.Exists(finalPath))
            finalPath = $"{basePath} ({i++})";

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            ModsWatcher.EnableRaisingEvents = false;
            Directory.Move(convertedOutput, finalPath);
            ModsWatcher.EnableRaisingEvents = true;
            Refresh();
        });

        foreach (var path in toDelete)
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            if (File.Exists(path)) File.Delete(path);
        }

        Global.logger.WriteLine($"Conversion complete! Mod saved to: {finalPath}", LoggerType.Info);
    }

    private void KillGMLoader_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            foreach (var proc in Process.GetProcessesByName("GMLoader"))
            {
                proc.Kill();
                Global.logger.WriteLine($"Killed GMLoader process (PID {proc.Id})", LoggerType.Info);
            }
        }
        catch (Exception ex)
        {
            Global.logger.WriteLine($"Failed to kill GMLoader: {ex.Message}", LoggerType.Error);
        }
    }

    #endregion

    #region App Customization

    private void InitThemes()
    {
        RestoreFolderFromResource("CustomAssets", Global.assemblyLocation);
        foreach (var name in themebrushes)
        {
            if (!defaultBrushHexes.ContainsKey(name))
                defaultBrushHexes[name] = PLUSThemes.Get_BrushColorAsHex($"{name}Brush");
            Theme_Update(name, true);
        }

        ApplyTransparentBoxes(true);
        LoadThemePresets();
        ApplyBackgroundImage();
    }

    private void LoadThemePresets()
    {
        var themesPath = Path.Combine(Global.assemblyLocation, "Themes");
        if (!Directory.Exists(themesPath)) return;

        ThemePresetsCombo.Items.Clear();
        foreach (var file in Directory.GetFiles(themesPath))
            if (Path.GetExtension(file).Equals(".potheme", StringComparison.OrdinalIgnoreCase))
                ThemePresetsCombo.Items.Add(Path.GetFileNameWithoutExtension(file));

        if (ThemePresetsCombo.Items.Count > 0)
            ThemePresetsCombo.SelectedIndex = 0;
    }

    public void Theme_Update(string brushname, bool skippicker = false)
    {
        if (skippicker)
        {
            var saved = PLUSSavesystem.read_ini("Themes", brushname);
            if (!string.IsNullOrEmpty(saved) && PLUSThemes.validhex(saved))
                PLUSThemes.Set_BrushColor($"{brushname}Brush", saved);
            return;
        }

        Themes_GrabColor(brushname);
    }

    private async void Themes_GrabColor(string brushname) => await Themes_GrabColorAsync(brushname);

    private async Task Themes_GrabColorAsync(string brushname)
    {
        var current = PLUSSavesystem.read_ini("Themes", brushname,
            defaultBrushHexes.GetValueOrDefault(brushname, "#131313"));
        var hex = await ShowColorPickerDialog(current);
        if (hex != null && PLUSThemes.validhex(hex))
        {
            PLUSSavesystem.write_ini("Themes", brushname, hex);
            PLUSThemes.Set_BrushColor($"{brushname}Brush", hex);
            PLUSrefresh();
        }
    }

    private async Task<string?> ShowColorPickerDialog(string current)
    {
        if (!PLUSThemes.validhex(current)) current = "#000000";
        var initialColor = Color.TryParse(current, out var c) ? c : Colors.Black;
        var colorView = new ColorView
        {
            Color = initialColor,
            IsAlphaEnabled = false,
            IsAlphaVisible = false
        };
        var dialog = new Window
        {
            Title = "Pick a Color",
            Width = 400,
            Height = 500,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Children =
                {
                    colorView,
                    new Button
                    {
                        Content = "OK",
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(8)
                    }
                }
            }
        };
        string? result = null;
        var okButton = ((StackPanel)dialog.Content).Children.OfType<Button>().First();
        okButton.Click += (_, _) =>
        {
            var col = colorView.Color;
            result = PLUSThemes.rgb_to_hex(col.R, col.G, col.B);
            dialog.Close();
        };
        await dialog.ShowDialog(this);
        return result;
    }

    public void Themes_Reset(string brushname)
    {
        PLUSSavesystem.delete_ini_value("Themes", brushname);
        PLUSThemes.Set_BrushColor($"{brushname}Brush", defaultBrushHexes.GetValueOrDefault(brushname, "#131313"));
    }

    private void ApplyTransparentBoxes(bool init = false)
    {
        var transparencysettings = new Dictionary<string, double>();
        foreach (var key in transparentboxes)
        {
            var value = PLUSSavesystem.read_ini("Themes", $"Transparency_{key}", "100");
            var slider = this.FindControl<Slider>($"Transparency_{key}");
            var parsed = double.TryParse(value, out var p) ? p : 100;
            transparencysettings[key] = parsed / 100.0;
            if (init && slider != null) slider.Value = parsed;
        }

        if (init) return;

        var innerColor = Colors.Black;
        if (Application.Current?.Resources.TryGetValue("InnerBrush", out var innerRes) == true
            && innerRes is ISolidColorBrush innerScb)
            innerColor = innerScb.Color;

        var modGridOpacity = 0.75 * transparencysettings["ModGrid"];
        if (ModGridBorder != null)
        {
            ModGridBorder.BorderBrush = new SolidColorBrush(innerColor) { Opacity = modGridOpacity };
            ModGridBorder.Background = new SolidColorBrush(innerColor) { Opacity = modGridOpacity };
        }

        if (FeedBoxBorder != null)
        {
            FeedBoxBorder.BorderBrush = new SolidColorBrush(innerColor) { Opacity = 0.75 };
            FeedBoxBorder.Background = new SolidColorBrush(innerColor) { Opacity = 0.75 };
        }

        var darkColor = Color.Parse("#202020");

        if (DescriptionWindow != null)
            DescriptionWindow.Background = new SolidColorBrush(darkColor)
                { Opacity = transparencysettings["ModDescription"] };

        if (ConsoleWindow != null)
            ConsoleWindow.Background = new SolidColorBrush(darkColor)
                { Opacity = transparencysettings["Logger"] };
    }

    private double GetTransparency(string key)
    {
        var value = PLUSSavesystem.read_ini("Themes", $"Transparency_{key}", "100");
        return double.TryParse(value, out var p) ? p / 100.0 : 1.0;
    }

    private async void ApplyBackgroundImage() => await ApplyBackgroundImageAsync();

    private async Task ApplyBackgroundImageAsync()
    {
        if (!Directory.Exists(CustomAssetsFolder)) return;
        var bgPath = Directory.GetFiles(CustomAssetsFolder)
            .FirstOrDefault(f =>
                Path.GetFileNameWithoutExtension(f).Equals("background", StringComparison.OrdinalIgnoreCase)
                && themeimageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));

        if (string.IsNullOrEmpty(bgPath) || !File.Exists(bgPath))
        {
            if (this.TryFindResource("PrimaryBrush", out var res) && res is IBrush fallback)
                RootGrid.Background = fallback;
            return;
        }

        try
        {
            var bytes = File.ReadAllBytes(bgPath);
            using var ms = new MemoryStream(bytes);
            var bitmap = new Bitmap(ms);
            RootGrid.Background = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
        }
        catch
        {
        }
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var key = btn.Name?.Replace("Themes", "").Replace("Reset", "") ?? "";
        Theme_Update(key);
    }

    private void ThemeReset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn) return;
        var key = btn.Name?.Replace("Themes", "").Replace("Reset", "") ?? "";
        Themes_Reset(key);
        PLUSrefresh();
    }

    private void Transparent_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (sender is Slider slider)
        {
            PLUSSavesystem.write_ini("Themes", slider.Name, ((int)slider.Value).ToString());
            ApplyTransparentBoxes();
        }
    }

    private async void ThemesSave_Click(object sender, RoutedEventArgs e) => await ThemesSaveAsync();

    private async Task ThemesSaveAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Theme",
            DefaultExtension = "potheme",
            FileTypeChoices = new[] { new FilePickerFileType("PO Theme") { Patterns = new[] { "*.potheme" } } }
        });
        if (file == null) return;
        ThemesSaveFile(file.Path.LocalPath);
    }

    private async void ThemesLoad_Click(object sender, RoutedEventArgs e) => await ThemesLoadAsync();

    private async Task ThemesLoadAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Load Theme",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("PO Theme") { Patterns = new[] { "*.potheme" } } }
        });
        if (files.Count == 0) return;
        ThemesFileLoad(files[0].Path.LocalPath);
    }

    private void ThemesResetAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var brush in themebrushes)
            Themes_Reset(brush);

        if (Directory.Exists(CustomAssetsFolder))
        {
            var bgPath = Directory.GetFiles(CustomAssetsFolder)
                .FirstOrDefault(f =>
                    Path.GetFileNameWithoutExtension(f).Equals("background", StringComparison.OrdinalIgnoreCase)
                    && themeimageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(bgPath) && File.Exists(bgPath))
                File.Delete(bgPath);
        }

        if (this.TryFindResource("PrimaryBrush", out var res) && res is IBrush fallback)
            MainGrid.Background = fallback;

        foreach (var t in transparentboxes)
            PLUSSavesystem.write_ini("Themes", $"Transparency_{t}", "100");
        ApplyTransparentBoxes(true);
        PLUSrefresh();
    }

    private void ThemePresetsApply_Click(object sender, RoutedEventArgs e)
    {
        var theme = ThemePresetsCombo.SelectedItem as string;
        if (string.IsNullOrEmpty(theme)) return;
        var filepath = Path.Combine(Global.assemblyLocation, "Themes", $"{theme}.potheme");
        if (File.Exists(filepath))
        {
            ThemesFileLoad(filepath);
            Global.logger.WriteLine($"Applied theme: {theme}", LoggerType.Info);
        }
        else
        {
            Global.logger.WriteLine($"Theme file missing at: {filepath}", LoggerType.Error);
        }
    }

    private async void ThemesBackgroundUpload_Click(object sender, RoutedEventArgs e) => await ThemesBackgroundUploadAsync();

    private async Task ThemesBackgroundUploadAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Background Image",
            AllowMultiple = false,
            FileTypeFilter = new[]
                { new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp" } } }
        });
        if (files.Count == 0) return;
        var src = files[0].Path.LocalPath;
        Directory.CreateDirectory(CustomAssetsFolder);
        File.Copy(src, Path.Combine(CustomAssetsFolder, $"background{Path.GetExtension(src)}"), true);
        PLUSrefresh();
        ApplyBackgroundImage();
    }

    private void ThemesBackgroundReset_Click(object sender, RoutedEventArgs e)
    {
        if (Directory.Exists(CustomAssetsFolder))
        {
            var bgPath = Directory.GetFiles(CustomAssetsFolder)
                .FirstOrDefault(f =>
                    Path.GetFileNameWithoutExtension(f).Equals("background", StringComparison.OrdinalIgnoreCase)
                    && themeimageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(bgPath) && File.Exists(bgPath))
                File.Delete(bgPath);
        }

        if (this.TryFindResource("PrimaryBrush", out var res) && res is IBrush fallback)
            MainGrid.Background = fallback;
        PLUSrefresh();
    }

    private void AssetsFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(CustomAssetsFolder);
        Process.Start(new ProcessStartInfo { FileName = CustomAssetsFolder, UseShellExecute = true });
    }

    private void ThemesSaveFile(string path)
    {
        var theme = new Dictionary<string, string>
        {
            ["saveversion"] = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0"
        };
        foreach (var brush in themebrushes)
            theme[brush] = PLUSSavesystem.read_ini("Themes", brush, defaultBrushHexes.GetValueOrDefault(brush, ""));

        theme["background"] = "";
        var bgPath = Directory.Exists(CustomAssetsFolder)
            ? Directory.GetFiles(CustomAssetsFolder)
                .FirstOrDefault(f =>
                    Path.GetFileNameWithoutExtension(f).Equals("background", StringComparison.OrdinalIgnoreCase)
                    && themeimageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            : null;
        if (!string.IsNullOrEmpty(bgPath) && File.Exists(bgPath))
            theme["background"] = $"{Path.GetExtension(bgPath).TrimStart('.')};{PLUSThemes.Base64_SaveFile(bgPath)}";

        foreach (var t in transparentboxes)
            theme[$"Transparency_{t}"] = PLUSSavesystem.read_ini("Themes", $"Transparency_{t}", "100");

        File.WriteAllText(path, JsonSerializer.Serialize(theme, new JsonSerializerOptions { WriteIndented = true }));
        LoadThemePresets();
    }

    private void ThemesFileLoad(string path)
    {
        try
        {
            var theme = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            if (theme == null) return;

            foreach (var brush in themebrushes)
                if (theme.TryGetValue(brush, out var val))
                {
                    PLUSSavesystem.write_ini("Themes", brush, val);
                    Theme_Update(brush, true);
                }

            var bgPath = Directory.Exists(CustomAssetsFolder)
                ? Directory.GetFiles(CustomAssetsFolder)
                    .FirstOrDefault(f =>
                        Path.GetFileNameWithoutExtension(f).Equals("background", StringComparison.OrdinalIgnoreCase)
                        && themeimageExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                : null;
            if (!string.IsNullOrEmpty(bgPath) && File.Exists(bgPath))
                File.Delete(bgPath);

            if (theme.TryGetValue("background", out var bg) && bg.Contains(";"))
            {
                var parts = bg.Split(";");
                if (parts.Length == 2 && PLUSThemes.IsBase64String(parts[1]))
                    PLUSThemes.Base64_LoadFile(parts[1], Path.Combine(CustomAssetsFolder, $"background.{parts[0]}"));
            }

            foreach (var t in transparentboxes)
            {
                var val = theme.TryGetValue($"Transparency_{t}", out var tv) ? tv : "100";
                PLUSSavesystem.write_ini("Themes", $"Transparency_{t}", val);
            }

            ApplyTransparentBoxes(true);
            ApplyBackgroundImage();
            PLUSrefresh();
        }
        catch (Exception ex)
        {
            Global.logger.WriteLine($"Failed to load theme: {ex.Message}", LoggerType.Error);
        }
    }

    #endregion

    #region Assets & Audio

    private void RestoreMissingAssets_Click(object sender, RoutedEventArgs e)
    {
        Global.logger.WriteLine("Restoring assets...", LoggerType.Info);
        try
        {
            RestoreFolderFromResource("CustomAssets", Global.assemblyLocation);

            var srcThemes = Path.Combine(Global.appLocation, "Themes");
            var dstThemes = Path.Combine(Global.assemblyLocation, "Themes");
            if (Directory.Exists(srcThemes))
            {
                Directory.CreateDirectory(dstThemes);
                foreach (var f in Directory.GetFiles(srcThemes, "*.potheme"))
                {
                    var dst = Path.Combine(dstThemes, Path.GetFileName(f));
                    if (!File.Exists(dst)) File.Copy(f, dst);
                }
            }

            LoadThemePresets();
            ApplyBackgroundImage();
            Task.Run(async () => await PLUSMUSIC.InitializeAsync());
            Global.logger.WriteLine("Restoration complete.", LoggerType.Info);
        }
        catch (Exception ex)
        {
            Global.logger.WriteLine($"Restoration failed: {ex.Message}", LoggerType.Error);
        }
    }

    private void RestoreFolderFromResource(string folderName, string basePath)
    {
        var targetPath = Path.Combine(basePath, folderName);
        Directory.CreateDirectory(targetPath);

        var assembly = Assembly.GetExecutingAssembly();
        var prefix = $"PizzaOven.{folderName}.";

        foreach (var resource in assembly.GetManifestResourceNames().Where(r => r.StartsWith(prefix)))
        {
            var relativePath = resource.Substring(prefix.Length)
                .Replace('.', Path.DirectorySeparatorChar);

            var lastSep = relativePath.LastIndexOf(Path.DirectorySeparatorChar);
            if (lastSep != -1)
                relativePath = relativePath[..lastSep] + "." + relativePath[(lastSep + 1)..];

            var outputPath = Path.Combine(targetPath, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

            if (File.Exists(outputPath)) continue;

            using var input = assembly.GetManifestResourceStream(resource)!;
            using var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            input.CopyTo(output);
        }
    }

    private void RestoreALLAssets_Click(object sender, RoutedEventArgs e)
    {
        if (Directory.Exists(Global.customassetsfolder))
        {
            foreach (var file in Directory.GetFiles(Global.customassetsfolder, "*", SearchOption.AllDirectories))
                try
                {
                    File.Delete(file);
                }
                catch
                {
                }

            foreach (var dir in Directory.GetDirectories(Global.customassetsfolder, "*", SearchOption.AllDirectories))
                try
                {
                    if (Directory.GetFiles(dir).Length == 0 && Directory.GetDirectories(dir).Length == 0)
                        Directory.Delete(dir);
                }
                catch
                {
                }
        }

        var dstThemes = Path.Combine(Global.assemblyLocation, "Themes");
        if (Directory.Exists(dstThemes))
            foreach (var file in Directory.GetFiles(dstThemes, "*.potheme"))
                try
                {
                    File.Delete(file);
                }
                catch
                {
                }

        RestoreMissingAssets_Click(sender, e);
    }

    private void SoundVolume_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        PLUSSavesystem.write_ini("Audio", "SoundVolume", ((int)e.NewValue).ToString());
        PLUSMUSIC.ApplyCurrentVolume(true);
    }

    private void Mute_Click(object sender, RoutedEventArgs e)
    {
        HandlePLUStoggle("Audio", "Mute", false, "Mute");
    }

    private void UnfocusedMute_Click(object sender, RoutedEventArgs e)
    {
        HandlePLUStoggle("Audio", "UnfocusedMute", true, "UnfocusedMute");
    }
	
	private async void AddMusic_Click(object sender, RoutedEventArgs e)
	{
		var dialog = new OpenFileDialog
		{
			Filters =
			{
				new FileDialogFilter
				{
					Name = "Audio Files",
					Extensions = { "mp3", "wav", "ogg", "flac", "m4a", "aac" }
				},
				new FileDialogFilter
				{
					Name = "All Files",
					Extensions = { "*" }
				}
			}
		};

		var result = await dialog.ShowAsync(this);

		if (result == null || result.Length == 0)
			return;

		string soundPath = result[0];
		string tempmp3 = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mp3");

		PLUSSoundWindow.ConvertToMp3(soundPath, tempmp3);

		var window = new PLUSSoundWindow();
		window.filesToDelete.Add(tempmp3);

		window.Init(tempmp3, Path.Combine(Global.customassetsfolder, "Music", "Default", "BGMusic_Start.mp3"), Path.Combine(Global.customassetsfolder, "Music", "Default", "BGMusic_Loop.mp3"), 800, 500);

		await window.ShowDialog(this);
	}

    #endregion
}
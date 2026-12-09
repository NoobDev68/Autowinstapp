using System.Collections.Immutable;
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using Schneegans.Unattend;

namespace AutoInstall.Core;

/// <summary>
/// Builds a <see cref="Configuration"/> from the flat field set that mirrors the
/// online generator's form. Field names are kept identical so that bookmarked
/// generator URLs can be imported without loss.
/// </summary>
public sealed class Binder
{
  private readonly UnattendGenerator generator = new();

  public UnattendGenerator Generator => generator;

  public Configuration Bind(IReadOnlyDictionary<string, JsonElement> values)
  {
    var f = new FormValues(values);

    ILanguageSettings language = BindLanguage(f);
    IAccountSettings accounts = BindAccounts(f);
    IComputerNameSettings computerName = BindComputerName(f);
    IPESettings pe = BindPE(f);

    var config = Configuration.Default with
    {
      LanguageSettings = language,
      AccountSettings = accounts,
      LockoutSettings = BindLockout(f),
      PasswordExpirationSettings = BindPasswordExpiration(f),
      ProcessAuditSettings = f.Bool("ProcessAudit")
        ? new EnabledProcessAuditSettings(f.Bool("ProcessAuditCommandLine"))
        : new DisabledProcessAuditSettings(),
      ComputerNameSettings = computerName,
      TimeZoneSettings = BindTimeZone(f),
      WifiSettings = BindWifi(f),
      AppLockerSettings = BindAppLocker(f),
      ProcessorArchitectures = BindArchitectures(f),
      Bloatwares = BindBloatwares(f),
      ExpressSettings = f.Enum("ExpressSettings", ExpressSettingsMode.DisableAll),
      ScriptSettings = new ScriptSettings(BindScripts(f), f.Bool("RestartExplorer")),
      LockKeySettings = BindLockKeys(f),
      WallpaperSettings = BindWallpaper(f),
      LockScreenSettings = BindLockScreen(f),
      ColorSettings = BindColors(f),
      PESettings = pe,
      ActivationKey = f.Bool("UseActivationKey") ? new ProductKey(f.Str("ActivationKey")) : null,
      BypassNetworkCheck = f.Bool("BypassNetworkCheck"),
      EnableLongPaths = f.Bool("EnableLongPaths"),
      EnableRemoteDesktop = f.Bool("EnableRemoteDesktop"),
      HardenSystemDriveAcl = f.Bool("HardenSystemDriveAcl"),
      DeleteJunctions = f.Bool("DeleteJunctions"),
      AllowPowerShellScripts = f.Bool("AllowPowerShellScripts"),
      DisableLastAccess = f.Bool("DisableLastAccess"),
      PreventAutomaticReboot = f.Bool("PreventAutomaticReboot"),
      DisableSac = f.Bool("DisableSac"),
      DisableUac = f.Bool("DisableUac"),
      DisableSmartScreen = f.Bool("DisableSmartScreen"),
      DisableFastStartup = f.Bool("DisableFastStartup"),
      DisableSystemRestore = f.Bool("DisableSystemRestore"),
      TurnOffSystemSounds = f.Bool("TurnOffSystemSounds"),
      DisableAppSuggestions = f.Bool("DisableAppSuggestions"),
      DisableWidgets = f.Bool("DisableWidgets"),
      VBoxGuestAdditions = f.Bool("VBoxGuestAdditions"),
      VMwareTools = f.Bool("VMwareTools"),
      VirtIoGuestTools = f.Bool("VirtIoGuestTools"),
      ParallelsTools = f.Bool("ParallelsTools"),
      PreventDeviceEncryption = f.Bool("PreventDeviceEncryption"),
      ClassicContextMenu = f.Bool("ClassicContextMenu"),
      LeftTaskbar = f.Bool("LeftTaskbar"),
      HideTaskViewButton = f.Bool("HideTaskViewButton"),
      ShowFileExtensions = f.Bool("ShowFileExtensions"),
      ShowAllTrayIcons = f.Bool("ShowAllTrayIcons"),
      HideFiles = f.Enum("HideFiles", HideModes.Hidden),
      HideEdgeFre = f.Bool("HideEdgeFre"),
      DisableEdgeStartupBoost = f.Bool("DisableEdgeStartupBoost"),
      MakeEdgeUninstallable = f.Bool("MakeEdgeUninstallable"),
      DeleteEdgeDesktopIcon = f.Bool("DeleteEdgeDesktopIcon"),
      LaunchToThisPC = f.Bool("LaunchToThisPC"),
      DisableWindowsUpdate = f.Bool("DisableWindowsUpdate"),
      DisablePointerPrecision = f.Bool("DisablePointerPrecision"),
      DeleteWindowsOld = f.Bool("DeleteWindowsOld"),
      DisableBingResults = f.Bool("DisableBingResults"),
      HidePowerShellWindows = f.Bool("HidePowerShellWindows"),
      ShowEndTask = f.Bool("ShowEndTask"),
      KeepSensitiveFiles = f.Bool("KeepSensitiveFiles"),
      UseNarrator = f.Bool("UseNarrator"),
      DisableCoreIsolation = f.Str("CoreIsolationMode", "Enabled") == "Disabled",
      DisableAutomaticRestartSignOn = f.Bool("DisableAutomaticRestartSignOn"),
      HideInfoTip = f.Bool("HideInfoTip"),
      DisableWpbt = f.Bool("DisableWpbt"),
      PreventDeviceApps = f.Bool("PreventDeviceApps"),
      TaskbarSearch = f.Enum("TaskbarSearch", TaskbarSearchMode.Box),
      StartPinsSettings = BindStartPins(f),
      StartTilesSettings = BindStartTiles(f),
      TaskbarIcons = BindTaskbarIcons(f),
      Effects = BindEffects(f),
      DesktopIcons = BindDesktopIcons(f),
      StickyKeysSettings = BindStickyKeys(f),
      StartFolderSettings = BindStartFolders(f)
    };

    return config;
  }

  private ILanguageSettings BindLanguage(FormValues f)
  {
    if (f.Str("LanguageMode", "Unattended") == "Interactive")
    {
      return new InteractiveLanguageSettings();
    }

    LocaleAndKeyboard Pair(string localeKey, string keyboardKey)
    {
      return new LocaleAndKeyboard(
        Locale: generator.Lookup<UserLocale>(f.Str(localeKey, "en-US")),
        Keyboard: generator.Lookup<KeyboardIdentifier>(f.Str(keyboardKey, "00000409"))
      );
    }

    return new UnattendedLanguageSettings(
      ImageLanguage: generator.Lookup<ImageLanguage>(f.Str("UILanguage", "en-US")),
      LocaleAndKeyboard: Pair("Locale", "Keyboard"),
      LocaleAndKeyboard2: f.Bool("UseKeyboard2") ? Pair("Locale2", "Keyboard2") : null,
      LocaleAndKeyboard3: f.Bool("UseKeyboard3") ? Pair("Locale3", "Keyboard3") : null,
      GeoLocation: generator.Lookup<GeoLocation>(f.Str("GeoLocation", "244"))
    );
  }

  private static IAccountSettings BindAccounts(FormValues f)
  {
    switch (f.Str("UserAccountMode", "Unattended"))
    {
      case "Interactive":
        return new InteractiveMicrosoftAccountSettings();
      case "InteractiveLocal":
        return new InteractiveLocalAccountSettings();
    }

    var accounts = ImmutableList.CreateBuilder<Account>();
    for (int i = 0; i < 15; i++)
    {
      string name = f.Str($"AccountName{i}");
      if (string.IsNullOrWhiteSpace(name))
      {
        continue;
      }
      accounts.Add(new Account(
        name: name,
        displayName: f.Str($"AccountDisplayName{i}"),
        password: f.Str($"AccountPassword{i}"),
        group: f.Str($"AccountGroup{i}", Constants.UsersGroup)
      ));
    }

    IAutoLogonSettings autoLogon = f.Str("AutoLogonMode", "Own") switch
    {
      "None" => new NoneAutoLogonSettings(),
      "Builtin" => new BuiltinAutoLogonSettings(f.Str("BuiltinAdministratorPassword")),
      _ => new OwnAutoLogonSettings()
    };

    return new UnattendedAccountSettings(
      accounts: accounts.ToImmutable(),
      autoLogonSettings: autoLogon,
      obscurePasswords: f.Bool("ObscurePasswords")
    );
  }

  private static IComputerNameSettings BindComputerName(FormValues f)
  {
    return f.Str("ComputerNameMode", "Random") switch
    {
      "Custom" => new CustomComputerNameSettings(f.Str("ComputerName")),
      "Prompt" => new PromptComputerNameSettings(),
      "Script" => new ScriptComputerNameSettings(f.Str("ComputerNameScript")),
      _ => new RandomComputerNameSettings()
    };
  }

  private IPESettings BindPE(FormValues f)
  {
    IEditionSettings edition = f.Str("WindowsEditionMode", "Interactive") switch
    {
      "Generic" => new UnattendedEditionSettings(
        generator.Lookup<WindowsEdition>(f.Str("WindowsEdition", "pro"))
      ),
      "Custom" => new CustomEditionSettings(new ProductKey(f.Str("ProductKey"))),
      "Firmware" => new FirmwareEditionSettings(),
      _ => new InteractiveEditionSettings()
    };

    return f.Str("PEMode", "Default") switch
    {
      "Generated" => new GeneratePESettings(
        PartitionSettings: BindPartition(f),
        InstallFromSettings: BindInstallFrom(f),
        PagingFileSettings: BindPagingFile(f),
        DisableDefender: f.Bool("DisableDefender"),
        Disable8Dot3Names: f.Bool("Disable8Dot3Names"),
        PauseBeforeFormatting: f.Bool("PauseBeforeFormatting"),
        PauseBeforeReboot: f.Bool("PauseBeforeReboot"),
        CompactOs: f.Bool("CompactOs"),
        SkipIntegrityCheck: f.Bool("SkipIntegrityCheck")
      ),
      "Script" => new ScriptPESetttings(f.Str("PEScript")),
      _ => new DefaultPESettings(
        EditionSettings: edition,
        BypassRequirementsCheck: f.Bool("BypassRequirementsCheck"),
        UseConfigurationSet: f.Bool("UseConfigurationSet")
      )
    };
  }

  private IInstallFromSettings BindInstallFrom(FormValues f)
  {
    return f.Str("InstallFromMode", "Edition") switch
    {
      "Name" => new NameInstallFromSettings(f.Str("InstallFromName", "Windows 11 Pro")),
      "Index" => new IndexInstallFromSettings(f.Int("InstallFromIndex", 1)),
      "Interactive" => new InteractiveInstallFromSettings(),
      _ => new EditionInstallFromSettings(
        generator.Lookup<WindowsEdition>(f.Str("InstallFromEdition", "pro"))
      )
    };
  }

  private IPartitionSettings BindPartition(FormValues f)
  {
    switch (f.Str("PartitionMode", "Unattended"))
    {
      case "Custom":
        return new CustomPartitionSettings(f.Str("DiskpartScript"));
      case "Interactive":
        return new InteractivePartitionSettings();
    }

    return new UnattendedPartitionSettings(
      TargetDiskSettings: BindTargetDisk(f),
      PartitionLayout: f.Enum("PartitionLayout", PartitionLayout.Automatic),
      RecoveryMode: f.Enum("RecoveryMode", RecoveryMode.Partition),
      SystemSize: f.Int("SystemSize", Constants.SystemPartitionSize),
      RecoverySize: f.Int("RecoverySize", Constants.RecoveryPartitionSize)
    );
  }

  private static ITargetDiskSettings BindTargetDisk(FormValues f)
  {
    return f.Str("TargetDiskMode", "Generated") switch
    {
      "Script" => new ScriptTargetDiskSettings(f.Str("TargetDiskScript")),
      "Interactive" => new InteractiveTargetDiskSettings(),
      _ => new GeneratedTargetDiskSettings(
        minSizeGiB: f.Bool("TargetDiskSize") ? f.OptionalInt("TargetDiskMinSize") : null,
        maxSizeGiB: f.Bool("TargetDiskSize") ? f.OptionalInt("TargetDiskMaxSize") : null,
        index: f.Bool("TargetDiskIndex") ? f.OptionalInt("TargetDisk") : null,
        assertNoPartitions: f.Bool("TargetDiskNoPartitions"),
        assertInterfaceType: f.Bool("TargetDiskInterfaceType"),
        assertMediaType: f.Bool("TargetDiskMediaType")
      )
    };
  }

  private static IPagingFileSettings BindPagingFile(FormValues f)
  {
    return f.Str("PagingFileMode", "Automatic") switch
    {
      "Custom" => new CustomPagingFileSettings(
        InitialSizeMiB: f.Int("InitPagingFileSize", 2000),
        MaxSizeMiB: f.Int("MaxPagingFileSize", 4000)
      ),
      "None" => new NoPagingFileSettings(),
      _ => new AutomaticPagingFileSettings()
    };
  }

  private ILockoutSettings BindLockout(FormValues f)
  {
    return f.Str("LockoutMode", "Default") switch
    {
      "Disabled" => new DisableLockoutSettings(),
      "Custom" => new CustomLockoutSettings(
        lockoutThreshold: f.Int("LockoutThreshold", 10),
        lockoutDuration: f.Int("LockoutDuration", 10),
        lockoutWindow: f.Int("LockoutWindow", 10)
      ),
      _ => new DefaultLockoutSettings()
    };
  }

  private static IPasswordExpirationSettings BindPasswordExpiration(FormValues f)
  {
    return f.Str("PasswordExpirationMode", "Default") switch
    {
      "Unlimited" => new UnlimitedPasswordExpirationSettings(),
      "Custom" => new CustomPasswordExpirationSettings(f.OptionalInt("PasswordMaxAge")),
      _ => new DefaultPasswordExpirationSettings()
    };
  }

  private ITimeZoneSettings BindTimeZone(FormValues f)
  {
    return f.Str("TimeZoneMode", "Implicit") == "Explicit"
      ? new ExplicitTimeZoneSettings(generator.Lookup<TimeOffset>(f.Str("TimeZone", "UTC")))
      : new ImplicitTimeZoneSettings();
  }

  private IWifiSettings BindWifi(FormValues f)
  {
    return f.Str("WifiMode", "Interactive") switch
    {
      "Skip" => new SkipWifiSettings(),
      "Unattended" => new ParameterizedWifiSettings(
        Name: f.Str("WifiName"),
        Password: f.Str("WifiPassword"),
        ConnectAutomatically: true,
        Authentication: f.Enum("WifiAuthentication", WifiAuthentications.Open),
        NonBroadcast: f.Bool("WifiNonBroadcast")
      ),
      "FromProfile" => new XmlWifiSettings(f.Str("WifiProfileXml")),
      _ => new InteractiveWifiSettings()
    };
  }

  private static IAppLockerSettings BindAppLocker(FormValues f)
  {
    return f.Str("AppLockerMode", "Skip") == "Configure"
      ? new ConfigureAppLockerSettings(f.Str("AppLockerPolicyXml"))
      : new SkipAppLockerSettings();
  }

  private static ImmutableHashSet<ProcessorArchitecture> BindArchitectures(FormValues f)
  {
    var set = ImmutableHashSet.CreateBuilder<ProcessorArchitecture>();
    foreach (string value in f.List("ProcessorArchitecture"))
    {
      if (System.Enum.TryParse<ProcessorArchitecture>(value, ignoreCase: true, out var arch))
      {
        set.Add(arch);
      }
    }
    if (set.Count == 0)
    {
      set.Add(ProcessorArchitecture.amd64);
    }
    return set.ToImmutable();
  }

  private ImmutableList<Bloatware> BindBloatwares(FormValues f)
  {
    var result = ImmutableList.CreateBuilder<Bloatware>();
    foreach (Bloatware bloatware in generator.Bloatwares.Values)
    {
      if (f.Bool(bloatware.Id))
      {
        result.Add(bloatware);
      }
    }
    return result.ToImmutable();
  }

  private static ImmutableList<Script> BindScripts(FormValues f)
  {
    var result = ImmutableList.CreateBuilder<Script>();
    foreach (ScriptPhase phase in System.Enum.GetValues<ScriptPhase>())
    {
      for (int i = 0; i < 15; i++)
      {
        string content = f.Str($"{phase}Script{i}");
        if (string.IsNullOrWhiteSpace(content))
        {
          continue;
        }
        ScriptType type = f.Enum($"{phase}ScriptType{i}", ScriptType.Cmd);
        result.Add(new Script(content, phase, type));
      }
    }
    return result.ToImmutable();
  }

  private static ILockKeySettings BindLockKeys(FormValues f)
  {
    return f.Str("LockKeysMode", "Skip") == "Configure"
      ? new ConfigureLockKeySettings(
        CapsLock: new LockKeySetting(
          f.Enum("CapsLockInitial", LockKeyInitial.Off),
          f.Enum("CapsLockBehavior", LockKeyBehavior.Toggle)
        ),
        NumLock: new LockKeySetting(
          f.Enum("NumLockInitial", LockKeyInitial.Off),
          f.Enum("NumLockBehavior", LockKeyBehavior.Toggle)
        ),
        ScrollLock: new LockKeySetting(
          f.Enum("ScrollLockInitial", LockKeyInitial.Off),
          f.Enum("ScrollLockBehavior", LockKeyBehavior.Toggle)
        )
      )
      : new SkipLockKeySettings();
  }

  private static IStickyKeysSettings BindStickyKeys(FormValues f)
  {
    switch (f.Str("StickyKeysMode", "Default"))
    {
      case "Disabled":
        return new DisabledStickyKeysSettings();
      case "Custom":
        var flags = ImmutableHashSet.CreateBuilder<StickyKeys>();
        void Add(string field, StickyKeys flag)
        {
          if (f.Bool(field))
          {
            flags.Add(flag);
          }
        }
        Add("StickyKeysHotKeyActive", StickyKeys.HotKeyActive);
        Add("StickyKeysHotKeySound", StickyKeys.HotKeySound);
        Add("StickyKeysIndicator", StickyKeys.Indicator);
        Add("StickyKeysAudibleFeedback", StickyKeys.AudibleFeedback);
        Add("StickyKeysTriState", StickyKeys.TriState);
        Add("StickyKeysTwoKeysOff", StickyKeys.TwoKeysOff);
        return new CustomStickyKeysSettings(flags.ToImmutable());
      default:
        return new DefaultStickyKeysSettings();
    }
  }

  private static IWallpaperSettings BindWallpaper(FormValues f)
  {
    return f.Str("WallpaperMode", "Default") switch
    {
      "Solid" => new SolidWallpaperSettings(ParseColor(f.Str("WallpaperColor", "#008080"))),
      "Script" => new ScriptWallpaperSettings(f.Str("WallpaperScript")),
      _ => new DefaultWallpaperSettings()
    };
  }

  private static ILockScreenSettings BindLockScreen(FormValues f)
  {
    return f.Str("LockScreenMode", "Default") == "Script"
      ? new ScriptLockScreenSettings(f.Str("LockScreenScript"))
      : new DefaultLockScreenSettings();
  }

  private static IColorSettings BindColors(FormValues f)
  {
    if (f.Str("ColorMode", "Default") != "Custom")
    {
      return new DefaultColorSettings();
    }
    return new CustomColorSettings(
      SystemTheme: ParseTheme(f.Str("SystemColorTheme", "Light")),
      AppsTheme: ParseTheme(f.Str("AppsColorTheme", "Light")),
      EnableTransparency: f.Bool("EnableTransparency"),
      AccentColorOnStart: f.Bool("AccentColorOnStart"),
      AccentColorOnBorders: f.Bool("AccentColorOnBorders"),
      AccentColor: ParseColor(f.Str("AccentColor", "#0078D4"))
    );
  }

  private static ColorTheme ParseTheme(string value)
  {
    return value.Equals("Dark", StringComparison.OrdinalIgnoreCase)
      ? ColorTheme.Dark
      : ColorTheme.Light;
  }

  private static Color ParseColor(string value)
  {
    string text = value.Trim().TrimStart('#');
    if (text.Length == 6 &&
        int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
    {
      return Color.FromArgb(
        255,
        (rgb >> 16) & 0xFF,
        (rgb >> 8) & 0xFF,
        rgb & 0xFF
      );
    }
    return Color.FromArgb(255, 0x00, 0x78, 0xD4);
  }

  private static IStartPinsSettings BindStartPins(FormValues f)
  {
    return f.Str("StartPinsMode", "Default") switch
    {
      "Empty" => new EmptyStartPinsSettings(),
      "Custom" => new CustomStartPinsSettings(f.Str("StartPinsJson")),
      _ => new DefaultStartPinsSettings()
    };
  }

  private static IStartTilesSettings BindStartTiles(FormValues f)
  {
    return f.Str("StartTilesMode", "Default") switch
    {
      "Empty" => new EmptyStartTilesSettings(),
      "Custom" => new CustomStartTilesSettings(f.Str("StartTilesXml")),
      _ => new DefaultStartTilesSettings()
    };
  }

  private static ITaskbarIcons BindTaskbarIcons(FormValues f)
  {
    return f.Str("TaskbarIconsMode", "Default") switch
    {
      "Empty" => new EmptyTaskbarIcons(),
      "Custom" => new CustomTaskbarIcons(f.Str("TaskbarIconsXml")),
      _ => new DefaultTaskbarIcons()
    };
  }

  private static IEffects BindEffects(FormValues f)
  {
    switch (f.Str("EffectsMode", "Default"))
    {
      case "Performance":
        return new BestPerformanceEffects();
      case "Appearance":
        return new BestAppearanceEffects();
      case "Custom":
        var settings = ImmutableDictionary.CreateBuilder<Effect, bool>();
        foreach (Effect effect in System.Enum.GetValues<Effect>())
        {
          settings[effect] = f.Bool(effect.ToString());
        }
        return new CustomEffects(settings.ToImmutable());
      default:
        return new DefaultEffects();
    }
  }

  private IDesktopIconSettings BindDesktopIcons(FormValues f)
  {
    if (f.Str("DesktopIconsMode", "Default") != "Custom")
    {
      return new DefaultDesktopIconSettings();
    }
    var settings = new Dictionary<DesktopIcon, bool>();
    foreach (DesktopIcon icon in generator.DesktopIcons.Values)
    {
      settings[icon] = f.Bool("Icon" + icon.Id);
    }
    return new CustomDesktopIconSettings(settings);
  }

  private IStartFolderSettings BindStartFolders(FormValues f)
  {
    if (f.Str("StartFoldersMode", "Default") != "Custom")
    {
      return new DefaultStartFolderSettings();
    }
    var settings = new Dictionary<StartFolder, bool>();
    foreach (StartFolder folder in generator.StartFolders.Values)
    {
      settings[folder] = f.Bool("StartFolder" + folder.Id);
    }
    return new CustomStartFolderSettings(settings);
  }
}

internal sealed class FormValues(IReadOnlyDictionary<string, JsonElement> values)
{
  public string Str(string name, string fallback = "")
  {
    if (!values.TryGetValue(name, out JsonElement element))
    {
      return fallback;
    }
    return element.ValueKind switch
    {
      JsonValueKind.String => element.GetString() ?? fallback,
      JsonValueKind.True => "true",
      JsonValueKind.False => "false",
      JsonValueKind.Number => element.GetRawText(),
      _ => fallback
    };
  }

  public bool Bool(string name)
  {
    if (!values.TryGetValue(name, out JsonElement element))
    {
      return false;
    }
    return element.ValueKind switch
    {
      JsonValueKind.True => true,
      JsonValueKind.False => false,
      JsonValueKind.Number => element.TryGetInt64(out long number) && number != 0,
      JsonValueKind.String => IsTrue(element.GetString()),
      _ => false
    };
  }

  private static bool IsTrue(string? value)
  {
    return value is not null &&
      (value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
       value.Equals("on", StringComparison.OrdinalIgnoreCase) ||
       value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
       value == "1");
  }

  public int Int(string name, int fallback)
  {
    return OptionalInt(name) ?? fallback;
  }

  public int? OptionalInt(string name)
  {
    if (!values.TryGetValue(name, out JsonElement element))
    {
      return null;
    }
    if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int number))
    {
      return number;
    }
    string text = element.ValueKind == JsonValueKind.String ? element.GetString() ?? "" : "";
    return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
      ? parsed
      : null;
  }

  public T Enum<T>(string name, T fallback) where T : struct, System.Enum
  {
    return System.Enum.TryParse(Str(name), ignoreCase: true, out T parsed) ? parsed : fallback;
  }

  public string[] List(string name)
  {
    if (!values.TryGetValue(name, out JsonElement element))
    {
      return [];
    }
    if (element.ValueKind == JsonValueKind.Array)
    {
      return [.. element.EnumerateArray()
        .Where(e => e.ValueKind == JsonValueKind.String)
        .Select(e => e.GetString()!)
        .Where(s => s.Length > 0)];
    }
    if (element.ValueKind == JsonValueKind.String)
    {
      string value = element.GetString() ?? "";
      return value.Length == 0 ? [] : [value];
    }
    return [];
  }
}

public static class SiteDefaults
{
  private static readonly Lazy<string> json = new(() =>
  {
    using Stream stream = typeof(SiteDefaults).Assembly
      .GetManifestResourceStream("AutoInstall.Core.defaults.json")
      ?? throw new InvalidOperationException("Embedded defaults.json not found.");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  });

  public static string Json => json.Value;

  public static Dictionary<string, JsonElement> Values()
  {
    return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Json)
      ?? throw new InvalidOperationException("Could not parse defaults.json.");
  }
}

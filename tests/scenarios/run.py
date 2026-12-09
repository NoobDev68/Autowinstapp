import json
import re
import sys
import urllib.parse
import urllib.request
import urllib.error
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULTS = json.loads((ROOT / "src" / "AutoInstall.Core" / "defaults.json").read_text(encoding="utf-8"))

TEXTAREAS = {
    "TargetDiskScript", "DiskpartScript", "PEScript", "TaskbarIconsXml",
    "StartTilesXml", "StartPinsJson", "WifiProfileXml", "WallpaperScript",
    "LockScreenScript", "AppLockerPolicyXml",
}

base = {
    "LanguageMode": "Unattended",
    "UILanguage": "en-US",
    "Locale": "en-US",
    "Keyboard": "00000409",
    "GeoLocation": "244",
    "PEMode": "Default",
    "WindowsEditionMode": "Interactive",
    "WindowsEdition": "pro",
    "ProcessorArchitecture": "amd64",
    "UserAccountMode": "Unattended",
    "AccountName0": "Admin",
    "AccountDisplayName0": "",
    "AccountPassword0": "",
    "AccountGroup0": "Administrators",
    "AutoLogonMode": "Own",
    "PasswordExpirationMode": "Default",
    "LockoutMode": "Default",
    "ComputerNameMode": "Random",
    "TimeZoneMode": "Implicit",
    "HideFiles": "Hidden",
    "TaskbarSearch": "Box",
    "TaskbarIconsMode": "Default",
    "EffectsMode": "Default",
    "DesktopIconsMode": "Default",
    "StartFoldersMode": "Default",
    "StartTilesMode": "Default",
    "StartPinsMode": "Default",
    "CoreIsolationMode": "Enabled",
    "WifiMode": "Interactive",
    "ExpressSettings": "DisableAll",
    "LockKeysMode": "Skip",
    "StickyKeysMode": "Default",
    "ColorMode": "Default",
    "WallpaperMode": "Default",
    "LockScreenMode": "Default",
    "AppLockerMode": "Skip",
}

PE_GROUPS = {
    "Generated": [
        "PartitionMode", "TargetDiskMode", "TargetDiskNoPartitions", "TargetDiskInterfaceType",
        "TargetDiskMediaType", "TargetDiskSize", "TargetDiskMinSize", "TargetDiskMaxSize",
        "TargetDiskIndex", "TargetDisk", "PartitionLayout", "SystemSize", "RecoveryMode",
        "RecoverySize", "PagingFileMode", "InitPagingFileSize", "MaxPagingFileSize",
        "Disable8Dot3Names", "DisableDefender", "PauseBeforeFormatting", "PauseBeforeReboot",
        "CompactOs", "SkipIntegrityCheck",
    ],
    "Script": ["PEScript"],
}

EDITION_KEYS = ["WindowsEditionMode", "WindowsEdition", "ProductKey", "BypassRequirementsCheck", "UseConfigurationSet"]


def prepare(params):
    params = dict(params)
    pe = params.get("PEMode", "Default")
    if pe == "Default":
        for key in PE_GROUPS["Generated"] + PE_GROUPS["Script"]:
            params.pop(key, None)
    elif pe == "Generated":
        for key in EDITION_KEYS + PE_GROUPS["Script"]:
            params.pop(key, None)
    elif pe == "Script":
        for key in EDITION_KEYS + PE_GROUPS["Generated"]:
            params.pop(key, None)
    if params.get("PartitionMode") != "Unattended":
        for key in ["TargetDiskMode", "TargetDiskNoPartitions", "TargetDiskInterfaceType",
                    "TargetDiskMediaType", "TargetDiskSize", "TargetDiskMinSize", "TargetDiskMaxSize",
                    "TargetDiskIndex", "TargetDisk", "PartitionLayout", "SystemSize",
                    "RecoveryMode", "RecoverySize"]:
            params.pop(key, None)
    if params.get("TargetDiskMode") != "Generated":
        for key in ["TargetDiskNoPartitions", "TargetDiskInterfaceType", "TargetDiskMediaType",
                    "TargetDiskSize", "TargetDiskMinSize", "TargetDiskMaxSize", "TargetDiskIndex", "TargetDisk"]:
            params.pop(key, None)
    if params.get("LanguageMode") != "Unattended":
        for key in ["UILanguage", "Locale", "Keyboard", "UseKeyboard2", "Locale2", "Keyboard2",
                    "UseKeyboard3", "Locale3", "Keyboard3", "GeoLocation"]:
            params.pop(key, None)
    return params

SCENARIOS = {
    "pe-generated": {
        "PEMode": "Generated",
        "InstallFromMode": "Edition",
        "InstallFromEdition": "pro",
        "PartitionMode": "Unattended",
        "TargetDiskMode": "Generated",
        "PartitionLayout": "GPT",
        "SystemSize": "300",
        "RecoveryMode": "Partition",
        "RecoverySize": "1000",
        "PagingFileMode": "Custom",
        "InitPagingFileSize": "2048",
        "MaxPagingFileSize": "8192",
        "Disable8Dot3Names": "true",
        "DisableDefender": "true",
        "CompactOs": "true",
        "SkipIntegrityCheck": "true",
        "PauseBeforeFormatting": "true",
        "PauseBeforeReboot": "true",
    },
    "accounts": {
        "AccountName1": "Bob",
        "AccountDisplayName1": "Bob Smith",
        "AccountPassword1": "P@ssw0rd!",
        "AccountGroup1": "Users",
        "AutoLogonMode": "Builtin",
        "BuiltinAdministratorPassword": "Adm1n!",
        "ObscurePasswords": "true",
        "PasswordExpirationMode": "Custom",
        "PasswordMaxAge": "42",
        "LockoutMode": "Custom",
        "LockoutThreshold": "5",
        "LockoutWindow": "30",
        "LockoutDuration": "60",
        "ProcessAudit": "true",
        "ProcessAuditCommandLine": "true",
        "TimeZoneMode": "Explicit",
        "TimeZone": "W. Europe Standard Time",
        "ComputerNameMode": "Custom",
        "ComputerName": "AUTO-PC",
        "UseActivationKey": "true",
        "ActivationKey": "VK7JG-NPHTM-C97JM-9MPGT-3V66T",
        "BypassRequirementsCheck": "true",
        "UseConfigurationSet": "true",
    },
    "customization": {
        "EffectsMode": "Custom",
        "ControlAnimations": "true",
        "AnimateMinMax": "true",
        "TaskbarAnimations": "true",
        "DWMAeroPeekEnabled": "true",
        "MenuAnimation": "true",
        "TooltipAnimation": "true",
        "SelectionFade": "true",
        "DWMSaveThumbnailEnabled": "true",
        "CursorShadow": "true",
        "ListviewShadow": "true",
        "ThumbnailsOrIcon": "true",
        "ListviewAlphaSelect": "true",
        "DragFullWindows": "true",
        "ComboBoxAnimation": "true",
        "FontSmoothing": "true",
        "ListBoxSmoothScrolling": "true",
        "DropShadow": "true",
        "DesktopIconsMode": "Custom",
        "IconControlPanel": "true",
        "IconDocuments": "true",
        "IconDesktop": "true",
        "IconRecycleBin": "true",
        "StartFoldersMode": "Custom",
        "StartFolderSettings": "true",
        "StartFolderDownloads": "true",
        "StartFolderNetwork": "true",
        "StartPinsMode": "Custom",
        "StartPinsJson": '{"pinnedList":[]}',
        "StartTilesMode": "Custom",
        "StartTilesXml": '<LayoutModificationTemplate Version="1" xmlns="http://schemas.microsoft.com/Start/2014/LayoutModification" />',
        "TaskbarIconsMode": "Custom",
        "TaskbarIconsXml": '<LayoutModificationTemplate Version="1" xmlns="http://schemas.microsoft.com/Start/2014/LayoutModification" />',
        "ColorMode": "Custom",
        "SystemColorTheme": "Dark",
        "AppsColorTheme": "Dark",
        "AccentColor": "#0078D4",
        "AccentColorOnStart": "true",
        "AccentColorOnBorders": "true",
        "EnableTransparency": "true",
        "WallpaperMode": "Solid",
        "WallpaperColor": "#1E3A5F",
        "LockScreenMode": "Script",
        "LockScreenScript": "return [System.IO.File]::ReadAllBytes('C:\\lock.jpg');",
        "WifiMode": "Unattended",
        "WifiName": "MyNetwork",
        "WifiPassword": "secret123",
        "WifiAuthentication": "WPA2PSK",
        "WifiNonBroadcast": "true",
        "LockKeysMode": "Configure",
        "CapsLockInitial": "On",
        "CapsLockBehavior": "Ignore",
        "NumLockInitial": "On",
        "StickyKeysMode": "Custom",
        "StickyKeysHotKeyActive": "true",
        "StickyKeysIndicator": "true",
        "HideFiles": "None",
        "TaskbarSearch": "Hide",
        "CoreIsolationMode": "Disabled",
        "Remove3DViewer": "true",
        "RemoveCopilot": "true",
    },
    "interactive-minimal": {
        "LanguageMode": "Interactive",
        "UserAccountMode": "Interactive",
        "WifiMode": "Interactive",
        "ExpressSettings": "Interactive",
        "PEMode": "Default",
        "WindowsEditionMode": "Interactive",
        "ComputerNameMode": "Random",
        "TimeZoneMode": "Implicit",
        "PasswordExpirationMode": "Default",
    },
    "pe-script": {
        "PEMode": "Script",
        "PEScript": "@echo off\r\nrem custom PE script\r\n",
    },
    "partition-custom": {
        "PEMode": "Generated",
        "InstallFromMode": "Edition",
        "InstallFromEdition": "pro",
        "PartitionMode": "Custom",
        "DiskpartScript": "SELECT DISK=0\r\nCLEAN\r\nCREATE PARTITION PRIMARY\r\nASSIGN LETTER=S\r\nASSIGN LETTER=W\r\n",
        "PagingFileMode": "None",
    },
    "targetdisk-script": {
        "PEMode": "Generated",
        "InstallFromMode": "Edition",
        "InstallFromEdition": "pro",
        "PartitionMode": "Unattended",
        "TargetDiskMode": "Script",
        "TargetDiskScript": "WScript.Echo 0\r\n",
        "PartitionLayout": "MBR",
        "RecoveryMode": "None",
        "PagingFileMode": "Custom",
        "InitPagingFileSize": "1024",
        "MaxPagingFileSize": "2048",
    },
    "scripts": {
        "SystemScript0": "echo system",
        "SystemScriptType0": "Cmd",
        "DefaultUserScript0": "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_USERS\\DefaultUser\\Software\\Test]\r\n\"X\"=dword:00000001\r\n",
        "DefaultUserScriptType0": "Reg",
        "FirstLogonScript0": "Write-Output 'first logon'",
        "FirstLogonScriptType0": "Ps1",
        "UserOnceScript0": "WScript.Echo \"user once\"",
        "UserOnceScriptType0": "Vbs",
        "RestartExplorer": "true",
    },
    "start-menu-empty": {
        "StartPinsMode": "Empty",
        "StartTilesMode": "Empty",
        "TaskbarIconsMode": "Empty",
        "DesktopIconsMode": "Default",
        "StartFoldersMode": "Default",
    },

    "edition-custom": {
        "PEMode": "Default",
        "WindowsEditionMode": "Custom",
        "ProductKey": "VK7JG-NPHTM-C97JM-9MPGT-3V66T",
    },
    "edition-firmware": {
        "PEMode": "Default",
        "WindowsEditionMode": "Firmware",
    },
    "installfrom-name": {
        "PEMode": "Generated",
        "InstallFromMode": "Name",
        "InstallFromName": "Windows 11 Pro",
        "PartitionMode": "Unattended",
        "TargetDiskMode": "Interactive",
        "PartitionLayout": "Automatic",
        "SystemSize": "300",
        "RecoveryMode": "None",
    },
    "installfrom-index": {
        "PEMode": "Generated",
        "InstallFromMode": "Index",
        "InstallFromIndex": "2",
        "PartitionMode": "Unattended",
        "TargetDiskMode": "Interactive",
        "PartitionLayout": "Automatic",
        "SystemSize": "300",
        "RecoveryMode": "None",
        "PagingFileMode": "Automatic",
    },
    "computer-name-script": {
        "ComputerNameMode": "Script",
        "ComputerNameScript": "return 'PC-' + (Get-Random -Maximum 999)",
    },
    "computer-name-prompt": {
        "ComputerNameMode": "Prompt",
    },
    "wifi-profile": {
        "WifiMode": "FromProfile",
    },
    "applocker": {
        "AppLockerMode": "Configure",
    },
    "architectures": {
        "ProcessorArchitecture": ["x86", "amd64", "arm64"],
    },
    "autologon-none": {
        "AutoLogonMode": "None",
        "KeepSensitiveFiles": "true",
    },
    "express-enable": {
        "ExpressSettings": "EnableAll",
    },
    "sticky-disabled": {
        "StickyKeysMode": "Disabled",
    },
    "wallpaper-script": {
        "WallpaperMode": "Script",
        "WallpaperScript": "return [System.IO.File]::ReadAllBytes('C:\\wallpaper.jpg');",
    },
}


SCENARIOS["applocker"]["AppLockerPolicyXml"] = DEFAULTS["AppLockerPolicyXml"]
SCENARIOS["wifi-profile"]["WifiProfileXml"] = DEFAULTS["WifiProfileXml"]

API = "http://127.0.0.1:5188/api/generate"
OUT = ROOT / "tests" / "scenarios" / "out"
OUT.mkdir(parents=True, exist_ok=True)


def post_json(url, payload):
    data = json.dumps(payload).encode("utf-8")
    request = urllib.request.Request(url, data=data, headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(request) as response:
        return response.status, response.read()


def param_url(params):
    query = urllib.parse.urlencode(params, doseq=True)
    return "https://schneegans.de/windows/unattend-generator/?" + query


SITE_NAMESPACE = b"https://schneegans.de/windows/unattend-generator/"
OUR_NAMESPACE = b"urn:autowinstapp:unattend"


def normalize(xml):
    """Убирает из эталона сайта строки, которые мы намеренно не генерируем."""
    xml = re.sub(rb"[ \t]*<Commit>.*?</Commit>\r?\n", b"", xml, flags=re.DOTALL)
    xml = re.sub(rb"[ \t]*<Build>\s*</Build>\r?\n", b"", xml)
    return xml.replace(SITE_NAMESPACE, OUR_NAMESPACE)


def run(name):
    params = prepare({**base, **SCENARIOS[name]})
    url = param_url(params)
    download = url.replace("/unattend-generator/?", "/unattend-generator/download/?")
    print(f"[{name}] URL length {len(download)}")
    try:
        with urllib.request.urlopen(download, timeout=60) as response:
            golden = response.read()
    except urllib.error.HTTPError as error:
        body = error.read()[:1200].decode("utf-8", "replace")
        print(f"[{name}] SITE ERROR {error}: {body}")
        return False
    except Exception as error:
        print(f"[{name}] SITE ERROR {error}")
        return False
    if not golden.lstrip().startswith(b"<?xml"):
        print(f"[{name}] SITE returned non-XML: {golden[:200]!r}")
        return False
    (OUT / f"{name}.xml").write_bytes(golden)
    (OUT / f"{name}.json").write_text(json.dumps(params, ensure_ascii=False, indent=1), encoding="utf-8")

    status, ours = post_json(API, {"values": params, "url": url})
    if status != 200:
        print(f"[{name}] API ERROR {status}: {ours[:300]!r}")
        return False
    if normalize(ours) == normalize(golden):
        print(f"[{name}] MATCH ({len(golden)} bytes)")
        return True
    (OUT / f"{name}.ours.xml").write_bytes(ours)
    print(f"[{name}] MISMATCH golden={len(golden)} ours={len(ours)}")
    a = normalize(ours).decode("ascii", "replace").splitlines()
    b = normalize(golden).decode("ascii", "replace").splitlines()
    shown = 0
    for index in range(max(len(a), len(b))):
        left = a[index] if index < len(a) else "<missing>"
        right = b[index] if index < len(b) else "<missing>"
        if left != right:
            print(f"  line {index + 1}:\n    ours  : {left[:300]}\n    golden: {right[:300]}")
            shown += 1
            if shown >= 15:
                break
    return False


if __name__ == "__main__":
    names = sys.argv[1:] or list(SCENARIOS)
    results = {name: run(name) for name in names}
    print("\nSummary:")
    for name, ok in results.items():
        print(f"  {'OK  ' if ok else 'FAIL'} {name}")



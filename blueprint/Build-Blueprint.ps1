[CmdletBinding()]
param(
    [ValidateSet('Center','Island','Wallpaper','Dock','Hub','Editor','Notes','Voice','Chat','Startup','All')]
    [string[]]$Component = @('Center','Island'),
    [string]$Source = "",
    [string]$Output = (Join-Path $env:TEMP ("Blueprint-" + [guid]::NewGuid().ToString("N")))
)
$ErrorActionPreference = 'Stop'
if (!$Source) { $Source = "$PSScriptRoot/.." }
$sourceRoot = (Resolve-Path -LiteralPath $Source).Path
$bp = Join-Path $sourceRoot 'blueprint'
$voice = Join-Path $sourceRoot 'voice'
$installed = Join-Path $env:LOCALAPPDATA 'BlueDesktop'
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$outputRoot = [IO.Path]::GetFullPath($Output)
if ($outputRoot.Equals($installed,[StringComparison]::OrdinalIgnoreCase) -or
    $outputRoot.StartsWith($installed+'\',[StringComparison]::OrdinalIgnoreCase)) {
    throw '请选择独立的构建目录。'
}
if ((Test-Path $outputRoot) -and (Get-ChildItem -LiteralPath $outputRoot -Force | Select-Object -First 1)) {
    throw '构建目录须为空。'
}
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null
$common = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
    "/win32icon:$bp\Blue.ico",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
    '/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll',
    "/r:$framework\WPF\PresentationFramework.dll","/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\WindowsBase.dll")
function Build-BlueprintComponent([string]$Name,[string[]]$Units) {
    $target = Join-Path $outputRoot "$Name.exe"
    $inputs = @($Units)
    if ($Name -ne 'BlueprintStart') { $inputs += "$bp\Brand.cs" }
    & $compiler @common "/out:$target" @inputs
    if ($LASTEXITCODE -ne 0) { throw "编译失败 $Name" }
    Get-Item -LiteralPath $target | Select-Object FullName,Length
}
if ($Component -contains 'All') {
    $Component = 'Center','Island','Wallpaper','Dock','Hub','Editor','Notes','Voice','Chat','Startup'
}
foreach ($part in $Component) {
    switch ($part) {
        'Center' {
            Build-BlueprintComponent Blueprint @("/resource:$bp\Control.xaml,control.xaml","/resource:$bp\IslandNotice.wav,notice.wav",
                "/r:System.Security.dll","/r:System.Net.Http.dll","$bp\Pet\Companion.cs",
                "$bp\Control.cs","$bp\SideControl.cs","$bp\SideSettings.cs","$bp\Library.cs","$bp\PluginControl.cs","$bp\DesktopSignals.cs",
                "$sourceRoot\Projects.cs","$bp\AutoStart.cs","$bp\BlueprintStartup.cs","$voice\Rise.cs","$voice\RiseWindow.cs")
            Copy-Item "$outputRoot\Blueprint.exe" "$outputRoot\BlueControl.exe"
        }
        'Island' {
            $metadata = foreach ($name in 'Foundation','Media','Storage','UI','ApplicationModel','Devices') {
                "/r:$env:windir\System32\WinMetadata\Windows.$name.winmd"
            }
            Build-BlueprintComponent BlueIsland (@("/r:$framework\System.Runtime.dll","/r:$framework\System.Runtime.WindowsRuntime.dll",
                "/resource:$bp\Scroll.xaml,island.xaml","/resource:$bp\IslandNotice.wav,notice.wav","$bp\IslandPanels.cs","$bp\SideSettings.cs",
                "/r:System.Management.dll","/r:System.Security.dll","$bp\Notifications.cs","$bp\Devices.cs","$bp\LinkPanel.cs","$bp\Weather.cs","$bp\DesktopSignals.cs",
                "$voice\SuiteIsland.cs","$voice\IslandSpeech.cs","$voice\VoiceLink.cs") + $metadata)
        }
        'Wallpaper' {
            New-Item -ItemType Directory -Path "$outputRoot\Wallpaper" -Force | Out-Null
            Build-BlueprintComponent 'Wallpaper\BlueWallpaper' @("/r:$installed\Wallpaper\Microsoft.Web.WebView2.Core.dll",
                "/r:$installed\Wallpaper\Microsoft.Web.WebView2.WinForms.dll","$bp\SuiteWall.cs","$sourceRoot\Projects.cs",
                "$bp\DesktopSignals.cs","/resource:$bp\Atmosphere.js,atmosphere.js")
        }
        'Dock' {
            Build-BlueprintComponent BlueDock @("/r:System.Management.dll","/r:$framework\System.Runtime.dll","/r:$framework\System.Runtime.WindowsRuntime.dll",
                "/r:$env:windir\System32\WinMetadata\Windows.Devices.winmd","/r:$env:windir\System32\WinMetadata\Windows.Foundation.winmd",
                "/r:$framework\WPF\UIAutomationClient.dll","/r:$framework\WPF\UIAutomationTypes.dll",
                "$bp\DockTools.cs","$bp\DockOrbit.cs","$bp\TrayItems.cs","$bp\SideSettings.cs","$bp\QuickControls.cs","$voice\RiseWindow.cs","$bp\Widgets.cs","$bp\Bar.cs","$bp\VoiceMenu.cs","$voice\Catalog.cs","$voice\Rise.cs","$bp\DesktopSignals.cs")
            Copy-Item "$outputRoot\BlueDock.exe" "$outputRoot\BlueClock.exe"
        }
        'Hub' { Build-BlueprintComponent BlueHub @("/resource:$bp\Hub.xaml,Hub.xaml","$bp\Hub.cs","$voice\Catalog.cs","$voice\Rise.cs") }
        'Editor' { Build-BlueprintComponent BlueEditor @("/resource:$bp\manager.xaml,manager.xaml","$bp\Editor.cs","$voice\Rise.cs","$voice\RiseWindow.cs") }
        'Notes' { Build-BlueprintComponent BlueNotes @("/resource:$bp\NotesReady.xaml,Notes.xaml","$bp\Notes.cs") }
        'Chat' { Build-BlueprintComponent BlueChat @("$bp\NativeHost.cs","$voice\Target.cs","$voice\Catalog.cs") }
        'Voice' {
            $speech = Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Recurse -Filter System.Speech.dll | Select-Object -First 1
            if (!$speech) { throw '缺少 System.Speech.dll' }
            Build-BlueprintComponent BlueVoice @("/r:$framework\WPF\UIAutomationClient.dll","/r:$framework\WPF\UIAutomationTypes.dll",
                "/r:System.Security.dll","/r:System.Net.Http.dll",
                "/r:$($speech.FullName)","$bp\Voice.cs","$bp\CloudSpeech.cs","$bp\IslandDictation.cs","$voice\VoiceLink.cs","$voice\VoiceMeter.cs",
                "$voice\Composer.cs","$voice\Catalog.cs","$voice\Target.cs")
        }
        'Startup' { Build-BlueprintComponent BlueprintStart @("$bp\Start.cs","$bp\BlueprintStartup.cs") }
    }
}


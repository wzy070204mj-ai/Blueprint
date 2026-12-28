[CmdletBinding()]
param(
    [string]$Source = "",
    [string]$Installed = "$env:LOCALAPPDATA\BlueDesktop",
    [string]$OutputDir = "",
    [string]$Version = "1.1.0"
)

$ErrorActionPreference = 'Stop'
if (!$Source) { $Source = "$PSScriptRoot/../.." }
$sourceRoot = (Resolve-Path -LiteralPath $Source).Path
$bp = Join-Path $sourceRoot 'blueprint'
if (!$OutputDir) { $OutputDir = "$PSScriptRoot/out" }
$releaseSrc = Join-Path $bp 'release'
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'

$workDir = Join-Path $env:TEMP ("Blueprint-Pack-" + [guid]::NewGuid().ToString("N"))
$buildMain = Join-Path $workDir 'build-main'
$buildPet  = Join-Path $workDir 'build-pet'
$stage     = Join-Path $workDir 'stage'
$stubDir   = Join-Path $workDir 'stub'

New-Item -ItemType Directory -Force -Path $stage, $stubDir, $OutputDir | Out-Null

try {
    Write-Host "[1/6] 编译 C# 主组件..." -ForegroundColor Cyan
    powershell -NoProfile -ExecutionPolicy Bypass -File "$bp\Build-Blueprint.ps1" -Component All -Source $sourceRoot -Output $buildMain
    if ($LASTEXITCODE -ne 0) { throw "主组件编译失败" }

    Write-Host "[2/6] 编译桌宠 BluePet 与模型..." -ForegroundColor Cyan
    powershell -NoProfile -ExecutionPolicy Bypass -File "$bp\Pet\Build-Pet.ps1" -Output $buildPet
    if ($LASTEXITCODE -ne 0) { throw "桌宠编译失败" }

    Write-Host "[3/6] 编译卸载程序与安装程序壳..." -ForegroundColor Cyan
    $setupStub = Join-Path $stubDir 'BlueprintSetupStub.exe'
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
        "/win32icon:$bp\Blue.ico" `
        /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll `
        "/out:$setupStub" `
        "$releaseSrc\BlueprintSetup.cs"
    if ($LASTEXITCODE -ne 0) { throw "BlueprintSetup 编译失败" }

    Write-Host "[4/6] 组装干净的发布载荷 (Stage)..." -ForegroundColor Cyan
    # 4.1 拷贝编译产物
    Copy-Item "$buildMain\*" $stage -Recurse -Force
    Copy-Item "$buildPet\BluePet.exe" $stage -Force
    Copy-Item "$buildPet\Pet" $stage -Recurse -Force
    foreach ($model in Get-ChildItem "$stage\Pet\Models" -File) {
        $live = Join-Path "$Installed\Pet\Models" $model.Name
        if ((Get-FileHash $model.FullName).Hash -ne (Get-FileHash $live).Hash) { throw "Pet asset mismatch: $live" }
    }

    # 4.2 拷贝 7 套动态壁纸资源、WebView2 托管与原生加载器、许可证（明确排除 Runtime/status.txt/test.jpg/Gallery.html/BluePlayer.html）
    $wallStage = Join-Path $stage 'Wallpaper'
    New-Item -ItemType Directory -Force -Path $wallStage | Out-Null
    $wallAssets = @(
        'index.html','cover.jpg','loop.mp4',
        'snow.html','snow.png',
        'orbit.html','orbit.jpg','orbit.mp4',
        'rain.html','rain.png',
        'prairie.html','prairie.png',
        'earth.html','earth.jpg','Earth-Credits.txt',
        'summits.html','summits.png',
        'Horizon.js','Seasons.js',
        'LICENSE.txt','NOTICE.txt',
        'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll'
    )
    foreach ($f in $wallAssets) {
        $srcFile = Join-Path $Installed "Wallpaper\$f"
        if (-not (Test-Path -LiteralPath $srcFile)) { throw "缺少壁纸必需文件: $srcFile" }
        Copy-Item -LiteralPath $srcFile -Destination $wallStage -Force
    }

    & py -3.11 -I "$releaseSrc/restore.py" "$wallStage"
    if ($LASTEXITCODE -ne 0) { throw "Wallpaper build failed" }
    Copy-Item "$sourceRoot/LICENSE" "$stage/COPYING.txt"
    # 4.3 拷贝 BluePulse（含 _internal）
    $pulseSrc = Join-Path $bp 'dist/BluePulse'
    if (-not (Test-Path -LiteralPath "$pulseSrc\BluePulse.exe") -or -not (Test-Path -LiteralPath "$pulseSrc\_internal")) {
        throw "缺少 BluePulse 完整运行目录: $pulseSrc"
    }
    $pulseStage = New-Item -ItemType Directory -Path "$stage\BluePulse"
    Copy-Item "$pulseSrc\BluePulse.exe" $pulseStage.FullName
    Copy-Item "$pulseSrc\_internal" $pulseStage.FullName -Recurse
    & py -3.11 -I "$releaseSrc\BundleSpeech.py" $Installed $stage
    if ($LASTEXITCODE -ne 0) { throw "Speech bundle failed" }
    Copy-Item "$bp/Pet/asr_worker.py" "$stage/Speech/asr_worker.py" -Force
    $ready = '__EXIT__' | & "$stage\Speech\runtime311\python.exe" -I -B "$stage\Speech\asr_worker.py"
    if ($LASTEXITCODE -ne 0 -or $ready -ne 'READY') { throw "Speech runtime failed" }

    # 4.4 拷贝通用 UI 贴图与内置默认图标
    $rootAssets = @('EdgeL.png','EdgeC.png','EdgeR.png','Tide.png','Files.png','AllApps.png','Manage.png','Grid.png','Trash.png','Desktop.png')
    foreach ($f in $rootAssets) {
        $srcFile = Join-Path $Installed $f
        if (-not (Test-Path -LiteralPath $srcFile)) { throw "缺少必需 UI 贴图: $srcFile" }
        Copy-Item -LiteralPath $srcFile -Destination $stage -Force
    }
    $nativeStage = Join-Path $stage 'Native'
    New-Item -ItemType Directory -Force -Path $nativeStage | Out-Null
    $nativeIcons = @('AllApps-plain.png','Manage-plain.png','Grid-plain.png','Trash-plain.png','Desktop-plain.png','Files-plain.png')
    foreach ($f in $nativeIcons) {
        $srcFile = Join-Path $Installed "Native\$f"
        if (-not (Test-Path -LiteralPath $srcFile)) { throw "缺少内置图标: $srcFile" }
        Copy-Item -LiteralPath $srcFile -Destination $nativeStage -Force
    }

    # 4.5 生成通用、跨电脑可解析的默认 Applications.xml（零本机绝对路径）
    $defaultAppsXml = @'
<?xml version="1.0" encoding="utf-8"?>
<dock>
  <app id="Desktop" path="shell:Desktop" name="桌面文件" />
  <app id="Files" path="explorer.exe" name="文件资源管理器" />
</dock>
'@
    [IO.File]::WriteAllText((Join-Path $stage 'Applications.xml'), $defaultAppsXml, (New-Object System.Text.UTF8Encoding($false)))

    $manifest = Join-Path $workDir 'files.txt'
    Get-ChildItem $stage -File -Recurse | ForEach-Object { $_.FullName.Substring($stage.Length + 1) } | Set-Content -Encoding UTF8 $manifest
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
        "/win32icon:$bp\Blue.ico" `
        /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll `
        "/resource:$manifest,files.txt" "/out:$stage\BlueprintUninstall.exe" `
        "$releaseSrc\BlueprintUninstall.cs"
    if ($LASTEXITCODE -ne 0) { throw "BlueprintUninstall 编译失败" }

    Write-Host "[5/6] 执行隐私与本机路径残留审计..." -ForegroundColor Cyan
    $forbiddenNames = @('__pycache__','*.log','Config','Apps','Backups','Previous','ChatProfiles','Notes','Runtime','Stash.xml','IslandHistory.bin','BlueSwitch.exe','dock.png','panel0.png','test.jpg','status.txt')
    foreach ($bad in $forbiddenNames) {
        $found = Get-ChildItem $stage -Recurse -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -like $bad }
        if ($found) { throw "隐私审计失败：Stage 中包含禁止项 $($found[0].FullName)" }
    }
    $pathAudit = Get-ChildItem $stage -File -Include *.xml,*.json,*.txt,*.js,*.html -Recurse | Select-String -Pattern '[A-Za-z]:[\\/]+Users[\\/]+[^\\/]+[\\/]'
    if ($pathAudit) {
        $first = $pathAudit | Select-Object -First 1
        throw "隐私审计失败：检测到本机路径 $($first.Path):$($first.LineNumber)"
    }
    $keyAudit = Get-ChildItem $stage -File -Include *.xml,*.json,*.txt,*.js -Recurse | Select-String -CaseSensitive -Pattern '\bsk-(proj-|live-)?[A-Za-z0-9_-]{24,}|AIzaSy[0-9A-Za-z_-]{33}'
    if ($keyAudit) {
        $first = $keyAudit | Select-Object -First 1
        throw "隐私审计失败：检测到疑似 API 密钥 $($first.Path):$($first.LineNumber)"
    }

    Write-Host "[6/6] 压缩载荷并合成单文件正式安装包..." -ForegroundColor Cyan
    $payloadZip = Join-Path $workDir 'payload.zip'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $finalSetup = Join-Path $OutputDir "Blueprint-Setup-$Version.exe"
    $stubBytes = [IO.File]::ReadAllBytes($setupStub)
    $payloadInfo = Get-Item -LiteralPath $payloadZip
    $offset = [int64]$stubBytes.Length
    $length = [int64]$payloadInfo.Length
    $magic = [System.Text.Encoding]::ASCII.GetBytes('BPPKG001')

    $outStream = [IO.File]::Create($finalSetup)
    try {
        $outStream.Write($stubBytes, 0, $stubBytes.Length)
        $zipStream = [IO.File]::OpenRead($payloadZip)
        try { $zipStream.CopyTo($outStream) } finally { $zipStream.Dispose() }
        $offBytes = [BitConverter]::GetBytes($offset)
        $lenBytes = [BitConverter]::GetBytes($length)
        $outStream.Write($offBytes, 0, 8)
        $outStream.Write($lenBytes, 0, 8)
        $outStream.Write($magic, 0, 8)
    } finally {
        $outStream.Dispose()
    }

    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $fsHash = [IO.File]::OpenRead($finalSetup)
        try { $hash = ([BitConverter]::ToString($sha.ComputeHash($fsHash))).Replace('-','') } finally { $fsHash.Dispose() }
    } finally { $sha.Dispose() }
    $sizeMB = [Math]::Round((Get-Item -LiteralPath $finalSetup).Length / 1MB, 2)
    $fileCount = (Get-ChildItem $stage -Recurse -File).Count

    Write-Host ""
    Write-Host "=== Blueprint 正式安装包构建完成 ===" -ForegroundColor Green
    Write-Host "文件:   $finalSetup"
    Write-Host "版本:   $Version"
    Write-Host "包含:   $fileCount 个文件"
    Write-Host "大小:   $sizeMB MB"
    Write-Host "SHA256: $hash"
}
finally {
    if (Test-Path -LiteralPath $workDir) {
        Remove-Item -LiteralPath $workDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}



[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Output,[string]$Assets="$env:LOCALAPPDATA/BlueDesktop/Pet")
$ErrorActionPreference='Stop'
$dest=[IO.Path]::GetFullPath($Output)
if((Test-Path $dest) -and (Get-ChildItem $dest -Force | Select-Object -First 1)){throw "请选择独立的空目录"}
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$target="BluePet"
$units=@("$PSScriptRoot\Character.cs","$PSScriptRoot\Skeleton.cs","$PSScriptRoot\SkinMesh.cs","$PSScriptRoot\Expression.cs","$PSScriptRoot\Pet.cs","$PSScriptRoot\Companion.cs","$PSScriptRoot\Panel.cs","$PSScriptRoot\Conversation.cs","$PSScriptRoot\Speech.cs","$PSScriptRoot\Vision.cs")

$refs=@('/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll','/r:System.Net.Http.dll','/r:System.Security.dll',
 "/r:$framework\WPF\PresentationFramework.dll","/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\WindowsBase.dll")
New-Item -Path "$dest\Pet" -ItemType Directory -Force | Out-Null
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/win32icon:$PSScriptRoot\..\Blue.ico" "/out:$dest\$target.exe" @refs @units "$PSScriptRoot\..\Brand.cs"
if($LASTEXITCODE -ne 0){throw '编译失败'}
$models=New-Item -ItemType Directory -Path "$dest\Pet\Models" -Force
foreach($id in 0..8){
 foreach($suffix in @('-0.png','-1.png','-2.png','-0.rig','-1.rig','-2.rig')){
  Copy-Item -LiteralPath "$Assets\Models\$id$suffix" -Destination $models.FullName
 }
}
Copy-Item "$Assets\Credits.txt" "$dest\Pet"
Get-Item "$dest\$target.exe" | Select-Object FullName,Length

param([ValidateSet("Release","QA","Unit","Interaction","DeviceRead")][string]$Target="Release",
      [string]$OutDir=(Join-Path $PSScriptRoot "bin"))

$ErrorActionPreference="Stop"
$fw=Join-Path $env:windir "Microsoft.NET\Framework64\v4.0.30319"
$candidates=@(
    (Join-Path $env:ProgramFiles "Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe"),
    (Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe")
)
$compiler=(Get-ChildItem -Path $candidates -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1).FullName
$winmd=(Get-ChildItem -Path (Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\UnionMetadata\10.*\Windows.winmd") -ErrorAction SilentlyContinue | Sort-Object { [version]$_.Directory.Name } -Descending | Select-Object -First 1).FullName
if(!$compiler -or !$winmd){ throw "Install VS 2022 Build Tools (Roslyn) and Windows 10 SDK 19041 or later." }
[void](New-Item -ItemType Directory -Force -Path $OutDir)
$OutDir=(Resolve-Path -LiteralPath $OutDir).Path
$shared=@("/nologo","/codepage:65001","/langversion:latest","/platform:x64","/optimize+","/deterministic+","/debug-","/utf8output","/warn:4")
Push-Location $PSScriptRoot
try {
    if(!(Test-Path "Resources\Wave.ico")){
        & $compiler @shared "/out:$OutDir\IconBuilder.exe" /define:ICON /r:System.Drawing.dll IconBuilder.cs
        if($LASTEXITCODE){throw "Icon build failed"}
        & "$OutDir\IconBuilder.exe" "Resources\Wave.ico"
        if($LASTEXITCODE){throw "Icon generation failed"}
    }
    $argsList=@("/r:$winmd","/r:$fw\System.Runtime.dll","/r:$fw\System.Runtime.WindowsRuntime.dll",
       "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$fw\System.Xaml.dll",
       "/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\PresentationFramework.dll",
       "/r:$fw\System.Xml.Linq.dll","/r:$fw\System.Xml.dll","/r:$fw\System.Windows.Forms.dll","/r:$fw\System.Drawing.dll",
       "/win32icon:Resources\Wave.ico","/win32manifest:app.manifest")
    foreach($file in Get-ChildItem -LiteralPath Resources -File) { $argsList+="/resource:Resources\$($file.Name),$($file.Name)" }
    $src=@(Get-ChildItem -File -Filter "*.cs" | Sort-Object Name | ForEach-Object {$_.FullName})
    if($Target -eq "Release"){
        $argsList+=@("/target:winexe","/main:WaveStudio.Program","/out:$OutDir\WaveStudio.exe")
    } else {
        $argsList+=@("/target:exe","/define:TEST","/main:WaveStudio.$Target","/out:$OutDir\$Target.exe")
        $src+="Tests\$Target.cs"
        if($Target -ne "DeviceRead" -and (Test-Path "Tests\Fixture.cs")){ $src+="Tests\Fixture.cs" }
    }
    & $compiler @shared @argsList @src
    if($LASTEXITCODE){throw "Compilation failed"}
} finally { Pop-Location }


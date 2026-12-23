# Build the launcher only. Its payload fingerprints are pinned to the original v16 package.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$out=Join-Path $root 'build\Installer'
$compiler=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $compiler -PathType Leaf)){throw 'Missing .NET Framework compiler'}
foreach($dir in @("$root\build",$out)){
  if((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){
    throw "Refusing a linked output directory: $dir"
  }
  [void][IO.Directory]::CreateDirectory($dir)
}
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /debug- /warn:4 /codepage:65001 "/out:$out\FiaSetup.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll "$PSScriptRoot\FiaSetup.cs"
if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
Write-Host "Built $out\FiaSetup.exe (launcher only, original v16 payload required)"

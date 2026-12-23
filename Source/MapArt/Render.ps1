param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$dest=[IO.Directory]::CreateDirectory($OutputDirectory).FullName
$tool=Join-Path $dest ('FiaAtlas-'+[Guid]::NewGuid().ToString('N')+'.exe')
& "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /target:exe "/reference:$fx\WPF\WindowsBase.dll" "/reference:$fx\WPF\PresentationCore.dll" "/reference:$fx\WPF\PresentationFramework.dll" "/reference:$fx\System.Xaml.dll" "/out:$tool" "$PSScriptRoot\Symbols.cs"
if($LASTEXITCODE -ne 0){throw "Symbol compilation failed"}
try{
  $proc=Start-Process -FilePath $tool -WindowStyle Hidden -Wait -PassThru -ArgumentList ('"'+$dest+'"')
  if($proc.ExitCode -ne 0){throw "Symbol generation failed"}
}finally{
  if(Test-Path -LiteralPath $tool -PathType Leaf){Remove-Item -LiteralPath $tool -Force}
}

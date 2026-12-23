param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$Dnlib,
    [string]$OriginalAssembly,
    [string]$GuideMaps,
    [switch]$TestCopy, [switch]$MapTest, [switch]$GuideTest, [switch]$HouseTest,
    [switch]$LooksTest, [switch]$SoundTest, [switch]$SummonTest, [switch]$SquadTest,
    [switch]$CombatTest, [switch]$MenuTest, [switch]$KeyboardTest
)
$ErrorActionPreference='Stop'
$tests=@($MapTest,$GuideTest,$HouseTest,$LooksTest,$SoundTest,$SummonTest,$SquadTest,$CombatTest,$MenuTest,$KeyboardTest) | Where-Object { $_.IsPresent }
if(@($tests).Count -gt 0 -and !$TestCopy){throw 'Test fixtures require -TestCopy'}
if(@($tests).Count -gt 1){throw 'Use a single test fixture'}
# Read the game and developer dependencies from explicit local paths.
# Generated files always stay outside the source tree and the live Managed folder.
$trainerDir=Split-Path -Parent $PSScriptRoot
$GameRoot=(Get-Item -LiteralPath $GameRoot).FullName
$Dnlib=(Get-Item -LiteralPath $Dnlib -Force).FullName
$managed=Join-Path $GameRoot 'ADVENTURE_Data\Managed'
if(!(Test-Path -LiteralPath "$GameRoot\ADVENTURE.exe" -PathType Leaf) -or !(Test-Path -LiteralPath $managed -PathType Container)){
  throw 'GameRoot must contain ADVENTURE.exe and ADVENTURE_Data\Managed'
}
if(!$OriginalAssembly){$OriginalAssembly=Join-Path $managed 'Assembly-CSharp.dll'}
$original=(Get-Item -LiteralPath $OriginalAssembly).FullName
$expected='FF828EF00FC4798306B33F38190A44274EE1B0DCF572A04FB6E9415C36E092CB'
if((Get-FileHash -Algorithm SHA256 -LiteralPath $original).Hash -ne $expected){
  throw 'Wrong game build or patched file. Supply a matching unmodified assembly with -OriginalAssembly.'
}
$build=Join-Path $trainerDir 'build'
$out=Join-Path $build 'Package'
$icons=Join-Path $build 'MapArt'
foreach($dir in @($build,$out,$icons)){
  if((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){
    throw "Refusing a linked build directory: $dir"
  }
  [void][IO.Directory]::CreateDirectory($dir)
}
if($TestCopy -and !(Test-Path -LiteralPath "$out\FiaTrainer.dll" -PathType Leaf)){throw 'Build once without -TestCopy first.'}
$compiler=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $compiler -PathType Leaf)){throw 'Missing 64-bit .NET Framework compiler'}
[void][Reflection.Assembly]::LoadFrom($Dnlib)
$references = @('mscorlib','netstandard','System','System.Core','UnityEngine.CoreModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.IMGUIModule','UnityEngine.Physics2DModule','UnityEngine.InputLegacyModule','UnityEngine.AnimationModule','UnityEngine.TextRenderingModule','UnityEngine.TextCoreModule','UnityEngine.ImageConversionModule','UnityEngine.ScreenCaptureModule','Unity.TextMeshPro','Unity.Localization','UnityEngine.AudioModule')
$references+=@('Unity.ResourceManager','Unity.Addressables','UnityEngine.AssetBundleModule','UnityEngine.ParticleSystemModule','UnityEngine.SpriteMaskModule','UnityEngine.PhysicsModule','UnityEngine.TilemapModule','UnityEngine.GridModule','Unity.RenderPipelines.Universal.Runtime','Unity.RenderPipelines.Core.Runtime')
$flags=@('/nologo','/noconfig','/nostdlib+','/target:library','/optimize+','/codepage:65001',"/reference:$original")
foreach($n in $references){$flags+="/reference:$managed\$n.dll"}
$src=Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | ForEach-Object FullName
if(!$TestCopy){
  # The icons are drawn from the C# geometry in this repository.
  & "$PSScriptRoot\MapArt\Render.ps1" -OutputDirectory $icons
  $mapArt=@(Get-ChildItem -LiteralPath $icons -Filter '*.png' -File | Sort-Object Name)
  if($mapArt.Count -ne 32){throw 'Expected 32 generated icons'}
  foreach($pic in $mapArt){$flags+="/resource:$($pic.FullName),MapArt.$($pic.Name)"}
  # Do not publish or silently collect the 80 game-derived background images.
  # GuideDetail.PaintTile uses its existing grid when the JPEG is absent.
  if($GuideMaps){
    $tiles=(Get-Item -LiteralPath $GuideMaps).FullName
    $names=@(Get-Content -LiteralPath "$PSScriptRoot\GuideMaps.txt" -Encoding UTF8)
    if($names.Count -ne 80 -or @($names|Sort-Object -Unique).Count -ne 80){throw 'Expected 80 unique scene names'}
    foreach($name in $names){
      if($name -notmatch '^[A-Za-z0-9_-]+\.jpg$'){throw "Unexpected scene name: $name"}
      $file=Join-Path $tiles $name
      if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing map: $name"}
      $flags+="/resource:$file,GuideMaps.$name"
    }
  }else{
    Write-Warning 'No -GuideMaps path supplied. F6 will use its grid instead of background images.'
  }
  $flags+="/resource:$PSScriptRoot\PrayerGlyph.bytes,PrayerGlyph.bytes"
  $flags+="/resource:$PSScriptRoot\OFL-LXGW.txt,OFL-LXGW.txt"
  & $compiler @flags "/out:$out\FiaTrainer.dll" @src
  if ($LASTEXITCODE){throw 'Compiler error'}
}
$mod=[dnlib.DotNet.ModuleDefMD]::Load([IO.File]::ReadAllBytes($original))
$helper=[dnlib.DotNet.ModuleDefMD]::Load([IO.File]::ReadAllBytes("$out\FiaTrainer.dll"))
$imp=[dnlib.DotNet.Importer]::new($mod,[dnlib.DotNet.ImporterOptions]::TryToUseTypeDefs)
function Import-HelperCall([string]$name) {
  $meth=$helper.Find('FiaTools.Panel',$false).FindMethod($name)
  if(!$meth){throw "Missing trainer method $name"}
  $call=$imp.Import([dnlib.DotNet.IMethod]$meth)
  # dnlib 3.x can create a ModuleRef to the helper for types in this very assembly.
  if($name -eq 'RemoveTarget') { $call.MethodSig.Params[1]=[dnlib.DotNet.ClassSig]::new($mod.Find('Event',$false)) }
  if($name -eq 'Bind') { $call.MethodSig.Params[0]=[dnlib.DotNet.ClassSig]::new($mod.Find('PlayerController',$false)) }
  $call
}
function Get-GameMethod([string]$class,[string]$method) {
  $target=$mod.Find($class,$false).FindMethod($method)
  if(!$target.HasBody){throw "Missing $class.$method"}
  $target
}
function New-CallOp([dnlib.DotNet.IMethod]$method){[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Call,$method)}
function Add-Entry([string]$class,[string]$method,[string]$fn,[bool]$instanceArg) {
  $body=(Get-GameMethod $class $method).Body
  $body.Instructions.Insert(0,(New-CallOp (Import-HelperCall $fn)))
  if($instanceArg){$body.Instructions.Insert(0,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))}
}
Add-Entry 'TitleManager' 'Start' 'Boot' $false
Add-Entry 'PlayerController' 'Start' 'Bind' $true
# Extend the native Heal entry and release checks. F uses the exact same animation
# and interrupts, but branches around the timer, healing, rune effects and sound.
$playerUpdate=(Get-GameMethod 'PlayerController' 'Update').Body
$byOffset=@{}
foreach($i in $playerUpdate.Instructions){ $byOffset[[int]$i.Offset]=$i }
foreach($offset in 0x188,0x198,0x504,0x5A0){
    $key=$byOffset[$offset]
    $axis=$offset -lt 0x500
    $expectedInput=if($axis){'System.Single UnityEngine.Input::GetAxisRaw(System.String)'}else{'System.Boolean UnityEngine.Input::GetKey(UnityEngine.KeyCode)'}
    if($key.OpCode.Name -ne 'call' -or $key.Operand.FullName -ne $expectedInput){throw "Unexpected input at $offset"}
    if(!$axis -and $byOffset[($offset-5)].Operand.Name.String -ne 'healKey'){throw 'Not a heal key'}
    $name=if($axis){'PrayerAxis'}else{'PrayerHeld'}
    $key.Operand=Import-HelperCall $name
}
$entry=$byOffset[0x5CB]
$resume=$byOffset[0x6FF]
$timer=$byOffset[0x5DF].Operand
if($entry.OpCode.Name -ne 'ldsfld' -or $entry.Operand.Name.String -ne 'ishealing' -or $timer.Name.String -ne 'healTimer' -or $resume.Operand.Name.String -ne 'soul'){ throw 'Unexpected heal block' }
$playerUpdate.SimplifyBranches()
$normal=[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldsfld,[dnlib.DotNet.IField]$entry.Operand)
$entry.OpCode=[dnlib.DotNet.Emit.OpCodes]::Call
$entry.Operand=Import-HelperCall 'PrayerGate'
$idx=$playerUpdate.Instructions.IndexOf($entry)
foreach($step in @(
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Brfalse,$normal)
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0)
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldc_R4,[single]0)
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Stfld,[dnlib.DotNet.IField]$timer)
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Br,$resume)
    $normal
)) { $idx++; $playerUpdate.Instructions.Insert($idx,$step) }
$playerUpdate.OptimizeBranches()
Add-Entry 'PlayerController' 'Update' 'Maintain' $false
# Only a completed purchase may mark a carriage arrival. Entering the station
# map, cancelling or failing its money check never executes this instruction.
Add-Entry 'Campfire' 'ReloadCurrentScene' 'RestParty' $false
Add-Entry 'SleepTeleport' 'Rest' 'RestParty' $false
$coach=(Get-GameMethod 'site' 'ClickYes').Body
$coach.SimplifyBranches()
$ride=@($coach.Instructions|Where-Object {$_.OpCode.Name -eq 'call' -and $_.Operand.FullName -eq 'System.Void UnityEngine.SceneManagement.SceneManager::LoadScene(System.String)'})
if($ride.Count -ne 1 -or $ride[0].Offset -ne 0x2A){throw 'Unexpected coach transition'}
$idx=$coach.Instructions.IndexOf($ride[0])
$coach.Instructions.Insert($idx,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Dup))
$coach.Instructions.Insert($idx+1,(New-CallOp (Import-HelperCall 'RideParty')))
$coach.OptimizeBranches()

function Add-PartyBrain([string]$name){
  $ty=$mod.Find($name,$false)
  # Ordinary scene changes arm the clone immediately. The original intro
  # and all its timing stay intact for a new summon or a paid journey.
  $start=(Get-GameMethod $name 'Start').Body.Instructions
  $before=$start[0]
  $i=0
  foreach($part in @(
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0)
    (New-CallOp (Import-HelperCall 'QuietArrival'))
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Brfalse_S,$before)
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0)
    (New-CallOp (Get-GameMethod $name 'showUpPose'))
    [dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ret)
  )){$start.Insert($i++,$part)}
  $update=(Get-GameMethod $name 'Update').Body
  $update.SimplifyBranches()
  $query=@($update.Instructions|Where-Object{$_.OpCode.Name -eq 'call' -and $_.Operand.FullName -eq 'UnityEngine.Collider2D[] UnityEngine.Physics2D::OverlapCircleAll(UnityEngine.Vector2,System.Single)'})
  if($query.Count -ne 1){throw "Unexpected detection in $name"}
  $at=$update.Instructions.IndexOf($query[0])
  $update.Instructions.Insert($at,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))
  $query[0].Operand=Import-HelperCall 'PartyTargets'
  $update.OptimizeBranches()

  $phys=(Get-GameMethod $name 'FixedUpdate').Body
  $phys.SimplifyBranches()
  $ops=$phys.Instructions
  $translations=@($ops|Where-Object{$_.OpCode.Name -eq 'callvirt' -and $_.Operand.FullName -eq 'System.Void UnityEngine.Transform::Translate(UnityEngine.Vector3)'})
  $count=if($name -eq 'FriendAI'){1}else{3}
  if($translations.Count -ne $count -or $ops[$ops.Count-1].OpCode.Name -ne 'ret' -or @($ops|Where-Object{$_.OpCode.Name -eq 'ret'}).Count -ne 1){throw "Unexpected movement in $name"}
  # The last Translate is walking. Earlier calls are native attack and dodge dashes.
  $walk=$translations[-1]
  $walk.OpCode=[dnlib.DotNet.Emit.OpCodes]::Call
  $walk.Operand=Import-HelperCall 'OriginalStep'
  $ops[$ops.Count-1].OpCode=[dnlib.DotNet.Emit.OpCodes]::Ldarg_0
  $hold=if($name -eq 'FriendAI'){'prepareTimer'}else{'dashTimer'}
  foreach($field in 'showUp','stunning',$hold,'SearchTimer'){
    $ref=$ty.FindField($field)
    if(!$ref){throw "Missing $name.$field"}
    $ops.Add([dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))
    $code=if($field -eq 'SearchTimer'){[dnlib.DotNet.Emit.OpCodes]::Ldflda}else{[dnlib.DotNet.Emit.OpCodes]::Ldfld}
    $ops.Add([dnlib.DotNet.Emit.Instruction]::Create($code,[dnlib.DotNet.IField]$ref))
  }
  $ops.Add((New-CallOp (Import-HelperCall 'SquadStep')))
  $ops.Add([dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ret))
  $phys.OptimizeBranches()
}
foreach($actor in 'FriendAI','FriendAI_2','FriendAI_3'){Add-PartyBrain $actor}

# Redirect the combat coordinates only. Do not retag a companion as Player,
# substitute the hero object, or affect collision, save or script callbacks.
$redirected=0
foreach($type in $mod.Types){
  if($type.Name.String -notmatch '^EnemyAI_\d+$' -or $type.Name.String -eq 'EnemyAI_31'){continue}
  $fixed=$type.FindMethod('FixedUpdate')
  if(!$fixed -or !$fixed.HasBody){continue}
  $ops=$fixed.Body.Instructions
  $positions=@()
  $ranges=@()
  for($k=2;$k -lt $ops.Count;$k++){
    $o=$ops[$k]
    if($o.OpCode.Name -eq 'ldfld' -and $o.Operand.Name.String -ceq 'distanceToPlayer'){$ranges+=$k}
    if($o.OpCode.Name -eq 'callvirt' -and $o.Operand.FullName -eq 'UnityEngine.Vector3 UnityEngine.Transform::get_position()' -and
       $ops[$k-1].Operand.FullName -eq 'UnityEngine.Transform UnityEngine.GameObject::get_transform()' -and
       $ops[$k-2].OpCode.Name -eq 'ldfld' -and $ops[$k-2].Operand.Name.String -ceq 'player'){$positions+=$k}
  }
  # Leave multi-target and custom scripted enemies to their original targeting.
  if($positions.Count -ne 1 -or $ranges.Count -eq 0){continue}
  $fixed.Body.SimplifyBranches()
  foreach($k in @(($positions+$ranges)|Sort-Object -Descending)){
    $entryName=if($k -eq $positions[0]){'GuardAim'}else{'GuardRange'}
    $ops.Insert($k+1,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))
    $ops.Insert($k+2,(New-CallOp (Import-HelperCall $entryName)))
  }
  $fixed.Body.OptimizeBranches()
  $redirected++
}
if($redirected -ne 28){throw "Unexpected number of single-target combat controllers $redirected"}

$audio=(Get-GameMethod 'soundManager' 'Awake').Body.Instructions
$audio.Insert(0,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ret))
$audio.Insert(0,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Brfalse_S,$audio[1]))
$audio.Insert(0,(New-CallOp (Import-HelperCall 'SkipArchiveAudio')))
$audio.Insert(0,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))
foreach ($class in 'FriendAI','FriendAI_2','FriendAI_3'){
   Add-Entry $class 'Update' 'Protect' $true
   # Preserve dodge and detection, but remove damage before returning.
   $body=(Get-GameMethod $class 'OnTriggerEnter2D').Body
   $body.SimplifyBranches()
   $ins=$body.Instructions
   for($idx=$ins.Count-1;$idx -ge 0;$idx--){
     if($ins[$idx].OpCode.Name -eq 'ret'){
       $ins[$idx].OpCode=[dnlib.DotNet.Emit.OpCodes]::Ldarg_0
       $ins.Insert($idx+1,(New-CallOp (Import-HelperCall 'Protect')))
       $ins.Insert($idx+2,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ret))
     }
   }
   $body.OptimizeBranches()
}
$ev=(Get-GameMethod 'Event' 'Update').Body
$ev.SimplifyBranches()
$calls=@($ev.Instructions | Where-Object {$_.OpCode.Name -eq 'call' -and $_.Operand.FullName -eq 'System.Void UnityEngine.Object::Destroy(UnityEngine.Object)'})
if($calls.Count -ne 1){throw 'Unexpected Event.Update structure'}
$idx=$ev.Instructions.IndexOf($calls[0])
$ev.Instructions[$idx].Operand=Import-HelperCall 'RemoveTarget'
$ev.Instructions.Insert($idx,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))
$ev.OptimizeBranches()
# Block the original game's direct keyboard polling while the overlay is active.
$pause=Import-HelperCall 'BlockGameInput'
$guarded=0
foreach($class in $mod.Types){
 $update=$class.FindMethod('Update')
 if(!$update -or !$update.HasBody){continue}
 $op=$update.Body.Instructions
 if(!($op | Where-Object {$_.OpCode.Name -eq 'call' -and $_.Operand.FullName -match 'UnityEngine.Input::Get(Key|Axis|Button)'} | Select-Object -First 1)){continue}
 $op.Insert(0,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ret))
 $op.Insert(0,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Brfalse_S,$op[1]))
 $op.Insert(0,(New-CallOp $pause))
 $guarded++
}
if($guarded -ne 31){throw 'Input guard failed'}
if ($TestCopy) {
 $qaDir=Join-Path $build 'QA'
 if($qaDir -eq $GameRoot){throw 'GameRoot and the disposable test copy must be separate.'}
 foreach($qaPath in @($qaDir,"$qaDir\ADVENTURE_Data","$qaDir\ADVENTURE_Data\Managed","$qaDir\TestData")){
    if((Test-Path -LiteralPath $qaPath) -and ((Get-Item -LiteralPath $qaPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){
      throw "Refusing a linked test directory: $qaPath"
    }
 }
 if(($GuideTest -or $MapTest -or $MenuTest -or $KeyboardTest) -and @($helper.Resources|Where-Object {$_.Name.String -like 'GuideMaps.*.jpg'}).Count -ne 80){
    throw 'Use a full build with -GuideMaps before running journal and map tests.'
 }
 $dest=Join-Path $qaDir 'ADVENTURE_Data\Managed'
 $fixture=Join-Path $PSScriptRoot 'Tests\Probe.cs'
 if($MapTest){$fixture=Join-Path $PSScriptRoot 'Tests\MapProbe.cs'}
 if($KeyboardTest){$fixture=Join-Path $PSScriptRoot 'Tests\KeyboardProbe.cs'}
 if($MenuTest){$fixture=Join-Path $PSScriptRoot 'Tests\MenuProbe.cs'}
 if($GuideTest){$fixture=Join-Path $PSScriptRoot 'Tests\GuideProbe.cs'}
 if($HouseTest){$fixture=Join-Path $PSScriptRoot 'Tests\HouseProbe.cs'}
 if($LooksTest){$fixture=Join-Path $PSScriptRoot 'Tests\GuestLooksProbe.cs'}
 if($SummonTest){$fixture=Join-Path $PSScriptRoot 'Tests\SummonProbe.cs'}
 if($SquadTest){$fixture=Join-Path $PSScriptRoot 'Tests\SquadProbe.cs'}
 if($CombatTest){$fixture=Join-Path $PSScriptRoot 'Tests\CombatProbe.cs'}
 if($SoundTest){$fixture=Join-Path $PSScriptRoot 'Tests\ExhibitProbe.cs'}
 if(!(Test-Path -LiteralPath $fixture) -or !(Test-Path -LiteralPath "$qaDir\ADVENTURE.exe")){throw 'Missing test copy or fixture'}
 $testData=Join-Path $qaDir 'TestData'
 [void](New-Item -ItemType Directory -Path $testData -Force)
 $replaced=0
 foreach($module in @($mod,$helper)){
   foreach($class in $module.GetTypes()){
    foreach($fn in $class.Methods){
     if(!$fn.HasBody){continue}
     foreach($op in $fn.Body.Instructions){
      if($op.OpCode.Name -eq 'ldstr' -and $op.Operand -ceq 'FiaAdventureData'){$op.Operand=$testData;$replaced++}
     }
    }
   }
 }
 if($replaced -ne 13){throw 'Isolation not complete'}
 & $compiler @flags "/reference:$out\FiaTrainer.dll" "/out:$dest\FiaProbe.dll" $fixture
 if($LASTEXITCODE){throw 'Probe compile failed'}
 $probe=[dnlib.DotNet.ModuleDefMD]::Load([IO.File]::ReadAllBytes("$dest\FiaProbe.dll"))
 $begin=$imp.Import([dnlib.DotNet.IMethod]$probe.Find('FiaProbe',$false).FindMethod('StartTest'))
 (Get-GameMethod 'TitleManager' 'Start').Body.Instructions.Insert(1,(New-CallOp $begin))
 if($KeyboardTest){
    # Replay discrete presses, held arrows, typed characters and pointer events in the disposable QA copy.
    $tester=$probe.Find('FiaProbe',$false)
    $inject=[dnlib.DotNet.Importer]::new($helper,[dnlib.DotNet.ImporterOptions]::TryToUseTypeDefs)
    $redirect=@{
        'System.Boolean UnityEngine.Input::GetKey(UnityEngine.KeyCode)'='Held'
        'System.Boolean UnityEngine.Input::GetKeyDown(UnityEngine.KeyCode)'='Press'
        'System.String UnityEngine.Input::get_inputString()'='Typed'
        'UnityEngine.Vector3 UnityEngine.Input::get_mousePosition()'='Mouse'
        'System.Boolean UnityEngine.Input::GetMouseButtonDown(System.Int32)'='Click'
    }
    $seen=@{}
    foreach($cls in @('FiaTools.Panel','FiaTools.AreaMap','FiaTools.PageArrows')){
        foreach($fn in $helper.Find($cls,$false).Methods){
            if(!$fn.HasBody){continue}
            foreach($op in $fn.Body.Instructions){
                if($op.OpCode.Name -ne 'call'){continue}
                $mock=$redirect[$op.Operand.FullName]
                if(!$mock){continue}
                $op.Operand=$inject.Import([dnlib.DotNet.IMethod]$tester.FindMethod($mock))
                $seen[$mock]=1
            }
        }
    }
    if($seen.Count -ne $redirect.Count){throw 'Failed to replay all keyboard inputs'}
 }
 if($SummonTest -or $SquadTest -or $CombatTest){
    # Inject input at the keyboard boundary in the disposable QA DLL only.
    $tester=$probe.Find('FiaProbe',$false)
    $inject=[dnlib.DotNet.Importer]::new($helper,[dnlib.DotNet.ImporterOptions]::TryToUseTypeDefs)
    $replay=0
    $inputMethods=@($helper.Find('FiaTools.Panel',$false).Methods)
    if($SummonTest){
        # Exercise the guide's F shortcut through its actual keyboard handler.
        $inputMethods+=$helper.Find('FiaTools.AreaMap',$false).FindMethod('GuideTick')
    }
    foreach($fn in $inputMethods){
      if(!$fn.HasBody){continue}
      foreach($op in $fn.Body.Instructions){
        if($op.OpCode.Name -ne 'call'){continue}
        $sig=$op.Operand.FullName
        if($sig -eq 'System.Boolean UnityEngine.Input::GetKey(UnityEngine.KeyCode)'){ $mock='Held' }
        elseif($sig -eq 'System.Boolean UnityEngine.Input::GetKeyDown(UnityEngine.KeyCode)'){ $mock='Press' }
        elseif($sig -eq 'System.Single UnityEngine.Input::GetAxisRaw(System.String)'){ $mock='Axis' }
        else{continue}
        $op.Operand=$inject.Import([dnlib.DotNet.IMethod]$tester.FindMethod($mock))
        $replay++
      }
    }
    if($SquadTest -or $CombatTest){
        # Observe the actual target consumed by the knife imp without changing it.
        $enemyBody=(Get-GameMethod 'EnemyAI_5' 'FixedUpdate').Body
        $enemyBody.SimplifyBranches()
        $trace=$enemyBody.Instructions
        $mark=@($trace|Where-Object{$_.OpCode.Name -eq 'call' -and $_.Operand.Name.String -eq 'GuardAim'})
        if($mark.Count -ne 1){throw 'Missing QA enemy aim'}
        $index=$trace.IndexOf($mark[0])+1
        $trace.Insert($index,[dnlib.DotNet.Emit.Instruction]::Create([dnlib.DotNet.Emit.OpCodes]::Ldarg_0))
        $trace.Insert($index+1,(New-CallOp ($imp.Import([dnlib.DotNet.IMethod]$tester.FindMethod('ObserveAim')))))
        $enemyBody.OptimizeBranches()
        $mocked=0
        foreach($name in 'PlayerController','Campfire','SleepTeleport'){
            $testOps=(Get-GameMethod $name 'Update').Body.Instructions
            for($j=1;$j -lt $testOps.Count;$j++){
                $op=$testOps[$j]
                if($op.OpCode.Name -ne 'call' -or ($name -eq 'PlayerController' -and $testOps[$j-1].Operand.Name.String -ne 'runKey')){continue}
                $sig=$op.Operand.FullName
                if($sig -eq 'System.Boolean UnityEngine.Input::GetKey(UnityEngine.KeyCode)'){$mock='Held'}
                elseif($sig -eq 'System.Boolean UnityEngine.Input::GetKeyDown(UnityEngine.KeyCode)'){$mock='Press'}
                elseif($sig -eq 'System.Boolean UnityEngine.Input::GetKeyUp(UnityEngine.KeyCode)'){$mock='Lift'}
                else{continue}
                $op.Operand=$imp.Import([dnlib.DotNet.IMethod]$tester.FindMethod($mock))
                $mocked++
            }
        }
        if($mocked -ne 5){throw "Unexpected number of QA keystrokes $mocked"}
    }
    if($replay -lt 5){throw 'Missing QA keyboard hooks'}
 }
 $helper.Write("$dest\FiaTrainer.dll")
 Write-Host "QA copy only, $replaced paths redirected"
} else { $dest=$out }
$mod.Write("$dest\Assembly-CSharp.dll")
$check=[dnlib.DotNet.ModuleDefMD]::Load([IO.File]::ReadAllBytes("$dest\Assembly-CSharp.dll"))
if($check.Types.Count -ne $mod.Types.Count -or !$check.GetAssemblyRefs().Name.String.Contains('FiaTrainer')){throw 'Patch validation failed'}
if(!$TestCopy -and ($check.GetAssemblyRefs().Name.String.Contains('FiaProbe') -or $helper.GetAssemblyRefs().Name.String.Contains('FiaProbe'))){throw 'Test hooks detected'}
if($check.GetModuleRefs() | Where-Object { $_.Name.String -like 'Fia*' }){throw 'Module reference instead of an assembly reference'}
if(!$TestCopy) {
   @('Assembly-CSharp.dll','FiaTrainer.dll') | ForEach-Object { (Get-FileHash -Algorithm SHA256 -LiteralPath "$out\$_").Hash } | Set-Content -LiteralPath "$out\checksums.txt" -Encoding ascii
}
Write-Host "OK - $guarded input guards. Built in $dest"

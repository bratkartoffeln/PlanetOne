[CmdletBinding()]
param([string]$ReferenceSave,[string]$PlayerPath,[switch]$CommandUiOnly,[switch]$SessionUiOnly,[switch]$PolishOnly,[switch]$FlightOnly,[switch]$InteractionOnly,[switch]$CourierSpacingOnly,[switch]$TankGateOnly,[switch]$ColonyTrafficOnly,[switch]$ResearchOnly,[switch]$StrategicOnly,[switch]$PatrolOnly,[switch]$SkyOnly,[switch]$BuildSidebarOnly,[switch]$SurfaceEdgeOnly,[switch]$WaterOnly,[switch]$SupplyNetworkOnly,[switch]$CargoRocketOnly,[switch]$CampaignOnly,[switch]$BalanceOnly,[switch]$PerformanceOnly,[switch]$GroundPhysicsOnly,[switch]$ShadowsOnly,[switch]$ColonizationOnly,[ValidateRange(1024,3840)][int]$Width=1440,[ValidateRange(720,2160)][int]$Height=900)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(-not $PlayerPath){$PlayerPath=Join-Path $projectRoot 'Builds\Windows\PlanetOne.exe'}
$PlayerPath=[IO.Path]::GetFullPath($PlayerPath)
if(-not (Test-Path -LiteralPath $PlayerPath)){throw 'Windows-Player fehlt.'}
$outputDirectory=Join-Path $projectRoot ('TestResults\Presentation\'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
# A separate native desktop, never switched to or activated. No global input injection.
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class PlanetOneIsolatedDesktop {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup {
  public int cb;public string reserved,desktop,title;public int x,y,width,height,xChars,yChars,fill,flags;public short show,reservedSize;public IntPtr reservedPtr,input,output,error;
 }
 [StructLayout(LayoutKind.Sequential)] struct ProcessInfo {public IntPtr process,thread;public uint processId,threadId;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
 [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string application,StringBuilder command,IntPtr processAttributes,IntPtr threadAttributes,bool inherit,uint flags,IntPtr environment,string directory,ref Startup startup,out ProcessInfo process);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
 [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out uint code);
 [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 static IntPtr desktopHandle;static ProcessInfo child;
 public static void Start(string executable,string arguments,string directory){
  string name="PlanetOneTest_"+Guid.NewGuid().ToString("N");
  desktopHandle=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x01ff,IntPtr.Zero);
  if(desktopHandle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
  var startup=new Startup{cb=Marshal.SizeOf(typeof(Startup)),desktop="winsta0\\"+name};
  if(!CreateProcess(executable,new StringBuilder("\""+executable+"\" "+arguments),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,directory,ref startup,out child)){
   int error=Marshal.GetLastWin32Error();CloseDesktop(desktopHandle);desktopHandle=IntPtr.Zero;throw new Win32Exception(error);
  }
 }
 public static bool Wait(){return WaitForSingleObject(child.process,10000)==0;}
 public static uint ExitCode(){uint code;GetExitCodeProcess(child.process,out code);return code;}
 public static void Close(){
  if(child.process!=IntPtr.Zero){if(WaitForSingleObject(child.process,0)!=0)TerminateProcess(child.process,124);WaitForSingleObject(child.process,5000);CloseHandle(child.thread);CloseHandle(child.process);child=new ProcessInfo();}
  if(desktopHandle!=IntPtr.Zero){CloseDesktop(desktopHandle);desktopHandle=IntPtr.Zero;}
 }
}
'@
# An invisible desktop can throttle DXGI flip presentation to four frames per second.
# Retain a real D3D11 window and IMGUI while presenting test frames through BitBlt.
$arguments='-force-d3d11-bitblt-model -planetOneSmoke -screen-width '+$Width+' -screen-height '+$Height+' -screen-fullscreen 0 -force-d3d11 -smokeOutput "'+$outputDirectory+'" -logFile "'+(Join-Path $outputDirectory 'player.log')+'"'
if($WaterOnly){
 if(-not $ReferenceSave){$ReferenceSave=Join-Path $projectRoot 'TestResults\Reference\waterways.json'}
 $arguments+=' -waterOnly'
}
if($ReferenceSave){$referencePath=(Resolve-Path -LiteralPath $ReferenceSave).Path;$arguments+=' -referenceSave "'+$referencePath+'"'}
if($StrategicOnly){$arguments+=' -strategicOnly'}
if($GroundPhysicsOnly){$arguments+=' -groundPhysicsOnly'}
if($ShadowsOnly){$arguments+=' -shadowsOnly'}
if($ColonizationOnly){$arguments+=' -colonizationOnly'}
if($ResearchOnly){$arguments+=' -researchOnly'}
if($PatrolOnly){$arguments+=' -patrolOnly'}
if($SkyOnly){$arguments+=' -skyOnly'}
if($FlightOnly){$arguments+=' -flightOnly'}
if($PolishOnly){$arguments+=' -polishOnly'}
if($PerformanceOnly){
 if(-not $ReferenceSave){throw 'Der Leistungstest benötigt einen F05-Siegstand als -ReferenceSave.'}
 $arguments+=' -performanceOnly'
}
if($BalanceOnly){$arguments+=' -balanceOnly'}
if($CampaignOnly){$arguments+=' -campaignOnly'}
if($CargoRocketOnly){$arguments+=' -cargoRocketOnly'}
if($SupplyNetworkOnly){$arguments+=' -supplyNetworkOnly'}
if($SurfaceEdgeOnly){$arguments+=' -surfaceEdgeOnly'}
if($BuildSidebarOnly){$arguments+=' -buildSidebarOnly'}
if($CourierSpacingOnly){$arguments+=' -courierSpacingOnly'}
if($ColonyTrafficOnly){
 if(-not $ReferenceSave){throw 'Der Lasttest benötigt eine Kopie des befestigten Referenzspielstands.'}
 $arguments+=' -colonyTrafficOnly'
}
if($TankGateOnly){$arguments+=' -tankGateOnly'}
if($InteractionOnly){$arguments+=' -interactionOnly'}
if($SessionUiOnly){$arguments+=' -sessionUiOnly'}
if($CommandUiOnly){$arguments+=' -commandUiOnly'}
try {
 [PlanetOneIsolatedDesktop]::Start($PlayerPath,$arguments,$projectRoot)
 $finished=$false
 # The expanded full suite includes three layouts, model hulls and both reference
 # performance stages. Individual performance budgets remain checked in the player.
 $fullSuite = -not ($PSBoundParameters.Keys -like '*Only')
 # Polish includes real-time vehicle manoeuvres and doors at the terrain speed limit.
 $waitIntervals = if ($fullSuite) { 180 } elseif ($PolishOnly) { 72 } else { 36 }
 for($i=0;$i -lt $waitIntervals;$i++){
  if([PlanetOneIsolatedDesktop]::Wait()){$finished=$true;break}
  Write-Output 'Isolierter GUI-Test laeuft; Arbeitsdesktop bleibt unveraendert.'
 }
 if(-not $finished){throw ('Isolierter GUI-Test nach '+($waitIntervals*10)+' Sekunden beendet.')}
 if([PlanetOneIsolatedDesktop]::ExitCode() -ne 0){throw ('Player fehlgeschlagen: '+$outputDirectory)}
 $report=Join-Path $outputDirectory 'smoke-result.txt'
 if(-not (Test-Path -LiteralPath $report)){throw 'Player lieferte kein Pruefprotokoll.'}
 $layouts=if($StrategicOnly -or $ResearchOnly -or $WaterOnly -or $FlightOnly -or $InteractionOnly -or $CourierSpacingOnly -or $ColonyTrafficOnly -or $PatrolOnly -or $SkyOnly -or $TankGateOnly -or $BuildSidebarOnly -or $SurfaceEdgeOnly -or $SupplyNetworkOnly -or $CargoRocketOnly -or $CampaignOnly -or $BalanceOnly -or $PerformanceOnly -or $GroundPhysicsOnly -or $ShadowsOnly -or $ColonizationOnly){@()}else{@('CommandCenter','OrbitalBridge','OpenSpace')}
 foreach($layout in $layouts){
  $views=if($PolishOnly){@('surface','space','type140','large')}elseif($SessionUiOnly){@('Home','NewGame','Save','Guide')}elseif($CommandUiOnly){@('building','unit')}else{@('surface','space')}
  foreach($view in $views){
   $imageName=if($PolishOnly){'polish-'+$layout+'-'+$view+'.png'}elseif($SessionUiOnly){'sessions-'+$layout+'-'+$view+'.png'}elseif($CommandUiOnly){'commands-'+$view+'-'+$layout+'.png'}else{'layout-'+$layout+'-'+$view+'.png'}
   $imagePath=Join-Path $outputDirectory $imageName
   if(-not (Test-Path -LiteralPath $imagePath) -or (Get-Item -LiteralPath $imagePath).Length -lt 1024){throw ('GUI-Bild fehlt: '+$imagePath)}
  }
 }
 if($BalanceOnly){
  foreach($name in @('unexplored-orbits','balance-solo-victory','balance-coalition-victory')){
   $imagePath=Join-Path $outputDirectory ($name+'.png')
   if(-not (Test-Path -LiteralPath $imagePath) -or (Get-Item -LiteralPath $imagePath).Length -lt 1024){throw ('Abnahmebild fehlt: '+$imagePath)}
  }
 }
 if($CampaignOnly -or $BalanceOnly){
  foreach($name in @('campaign-selection','campaign-first-victory','campaign-finale','campaign-timeout')){
   $imagePath=Join-Path $outputDirectory ($name+'.png')
   if(-not (Test-Path -LiteralPath $imagePath) -or (Get-Item -LiteralPath $imagePath).Length -lt 1024){throw ('Missionsbild fehlt: '+$imagePath)}
  }
 }
 if($CargoRocketOnly){
  foreach($name in @('rocket-01-loading','rocket-01-ignition','rocket-02-ascent','rocket-02-high-ascent','rocket-03-orbit','rocket-04-descent','rocket-05-unloading','freight-safety')){
   $imagePath=Join-Path $outputDirectory ($name+'.png')
   if(-not (Test-Path -LiteralPath $imagePath) -or (Get-Item -LiteralPath $imagePath).Length -lt 1024){throw ('Raketenbild fehlt: '+$imagePath)}
  }
 }
 if($InteractionOnly){
  foreach($name in @('direct-ground-attack-cursor.png','direct-space-attack-cursor.png','planet-focus-tracking.png','space-traffic-swept-models.png')){
   $imagePath=Join-Path $outputDirectory $name
   if(-not (Test-Path -LiteralPath $imagePath) -or (Get-Item -LiteralPath $imagePath).Length -lt 1024){throw ('Interaktionsbild fehlt: '+$imagePath)}
  }
 }
 if(Select-String -LiteralPath (Join-Path $outputDirectory 'player.log') -Pattern 'GUI Error|Exception:|Shader error' -Quiet){throw ('Fehler im Player-Log: '+$outputDirectory)}
 Get-Content -LiteralPath $report
 Write-Output ('Isolierte GUI-Bilder: '+$outputDirectory)
} finally {[PlanetOneIsolatedDesktop]::Close()}

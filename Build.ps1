[CmdletBinding()]
param([switch] $Test, [switch] $Setup, [string] $Compiler)
$ErrorActionPreference='Stop'
$net=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$libs=@('WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','System.Xaml','System','System.Core','System.Xml','System.Drawing','System.Windows.Forms','Microsoft.CSharp') | ForEach-Object { "/reference:$net\$_.dll" }
function Build-LauncherBinary([string]$file,[string]$entry,[string[]]$sources,[string]$kind='winexe') {
    & "$net\csc.exe" /nologo "/target:$kind" /optimize+ /platform:x64 /utf8output /codepage:65001 @libs "/main:$entry" '/win32icon:src\App Grid.ico' "/out:$file" @sources
    if($LASTEXITCODE -ne 0){throw "Error compiling $file"}
}
Push-Location $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\work")
    $sources=@('src\LaunchSignal.cs','src\App.cs','src\Art.cs','src\Catalog.cs','src\Discovery.cs','src\Steam.cs','src\QuickAccess.cs','src\Favorites.cs','src\FavoritesBar.cs','src\GridDrag.cs','src\GridMove.cs','src\Icons.cs','src\Launcher.cs','src\Categories.cs','src\Options.cs','src\Organizer.cs','src\AppMenu.cs','/resource:src\AppMenu.xaml,AppMenu.xaml')
    $sources+=@('src\ShortcutBinding.cs','src\SignIn.cs')
    Build-LauncherBinary 'App Grid.exe' 'Popup' $sources
    $shortcuts=@('src\GridShortcut.cs','src\WindowsKey.cs')
    Build-LauncherBinary 'Grid Shortcut.exe' 'GridKey' (@('src\LaunchSignal.cs','src\ShortcutBinding.cs')+$shortcuts)
    if($Test){
        $testSources=$sources+$shortcuts+@('tests\AppChecks.cs','tests\QualityChecks.cs','tests\DragChecks.cs','tests\FavoriteChecks.cs','tests\AppMenuChecks.cs','tests\ShortcutChecks.cs')
        Build-LauncherBinary 'work\Checks.exe' 'Checks' $testSources 'exe'
        & "$PSScriptRoot\work\Checks.exe"
        if($LASTEXITCODE -ne 0){throw 'App Grid checks failed'}
    }
    if($Setup){
        if(-not $Compiler){
            $candidates=@("$PSScriptRoot\work\Inno\ISCC.exe","$env:ProgramFiles\Inno Setup 7\ISCC.exe","$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe")
            $Compiler=$candidates|Where-Object {Test-Path -LiteralPath $_}|Select-Object -First 1
            if(-not $Compiler){$Compiler=(Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source}
        }
        if(-not $Compiler){throw 'Install Inno Setup 7 or supply -Compiler with the full path of ISCC.exe.'}
        & $Compiler /Qp 'installer\AppGrid.iss'
        if($LASTEXITCODE -ne 0){throw 'Installer build failed'}
        Get-FileHash -LiteralPath "$PSScriptRoot\dist\AppGrid-Setup-x64.exe"
    }
} finally {Pop-Location}

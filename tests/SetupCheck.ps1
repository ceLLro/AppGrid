[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Compiler)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    & $Compiler /Q /DSmokeTest 'installer\AppGrid.iss'
    if($LASTEXITCODE -ne 0){throw 'Could not compile the test installer'}
    $output=Join-Path $PWD ('work\install-check-'+[guid]::NewGuid().ToString('N'))
    $setup=(Resolve-Path -LiteralPath 'dist\AppGrid-Extraction-Test.exe').Path
    $arguments='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="'+$output+'"'
    $process=Start-Process -FilePath $setup -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Installer exited with $($process.ExitCode)"}
    foreach($file in 'App Grid.exe','Grid Shortcut.exe','LICENSE'){
        $name=if($file -eq 'LICENSE'){'LICENSE.txt'}else{$file}
        $source=(Get-FileHash -LiteralPath $file).Hash
        $installed=(Get-FileHash -LiteralPath (Join-Path $output $name)).Hash
        if($source -ne $installed){throw "Unexpected content in $name"}
        Write-Output "Verified $name"
    }
} finally {Pop-Location}

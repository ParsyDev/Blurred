# Builds the game and packs it with the .NET runtime into release\Blurred.zip, ready to unzip and play.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$work = Join-Path $root 'src\bin\pack'
$game = Join-Path $work 'Blurred'
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
New-Item -ItemType Directory -Force $game, (Join-Path $root 'release') | Out-Null

dotnet publish (Join-Path $root 'src\Blurred.csproj') -c Release -r win-x64 --self-contained false -o (Join-Path $work 'out') `
    -p:DebugType=none -p:AppHostDotNetSearch=AppRelative -p:AppHostRelativeDotNet=dotnet -v q --nologo
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
Get-ChildItem (Join-Path $work 'out') -File | Copy-Item -Destination $game
Copy-Item (Join-Path $root 'src\README.txt') $game
Copy-Item -Recurse (Join-Path $root 'sounds') (Join-Path $game 'sounds')

# The runtime, so that players do not have to install anything.
$dotnet = Split-Path (Get-Command dotnet).Source
$runtime = Get-ChildItem (Join-Path $dotnet 'shared\Microsoft.NETCore.App') -Directory | Where-Object Name -match '^10\.0\.\d+$' | Sort-Object { [version]$_.Name } | Select-Object -Last 1
foreach ($part in "shared\Microsoft.NETCore.App\$($runtime.Name)", "host\fxr\$($runtime.Name)") {
    $to = Join-Path $game "dotnet\$part"
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    Copy-Item -Recurse (Join-Path $dotnet $part) $to
}
foreach ($f in 'LICENSE.txt', 'ThirdPartyNotices.txt') { Copy-Item (Join-Path $dotnet $f) (Join-Path $game 'dotnet') }

$zip = Join-Path $root 'release\Blurred.zip'
if (Test-Path $zip) { Remove-Item -Force $zip }
& "$env:SystemRoot\System32\tar.exe" -a -cf $zip -C $work Blurred
if ($LASTEXITCODE -ne 0) { throw 'Packing failed.' }
Remove-Item -Recurse -Force $work
Write-Output "$zip  $([math]::Round((Get-Item $zip).Length / 1MB)) MB, .NET $($runtime.Name)"

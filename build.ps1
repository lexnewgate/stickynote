# Run from a PowerShell prompt with the .NET 10 SDK installed.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$name = 'StickyNote-win-x64'
$root = Join-Path $PSScriptRoot 'artifacts'
$stage = Join-Path $root ([Guid]::NewGuid().ToString('N'))
$dist = Join-Path $stage $name
New-Item -ItemType Directory -Force "$dist/tools", "$dist/licenses" | Out-Null

dotnet publish src/StickyNote.csproj -c Release -r win-x64 --self-contained true -o $dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }

$cli = 'gh_2.108.0_windows_amd64.zip'
if (!(Test-Path "$root/$cli")) {
    Invoke-WebRequest "https://github.com/cli/cli/releases/download/v2.108.0/$cli" -OutFile "$root/$cli"
}
if ((Get-FileHash "$root/$cli" -Algorithm SHA256).Hash -ne 'FBF16C540C4C167FD0B55DA15E52CD62EE47A36BDB54E3092583699EFF301EF7') {
    throw 'GitHub CLI checksum mismatch'
}
Expand-Archive "$root/$cli" "$stage/cli"
Copy-Item "$stage/cli/bin/gh.exe" "$dist/tools/"
Copy-Item "$stage/cli/LICENSE" "$dist/licenses/GitHub-CLI.txt"
Copy-Item 'LICENSE' "$dist/"
$assets = Get-Content -Raw 'src/obj/project.assets.json' | ConvertFrom-Json
$packages = $assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
$deps = Get-Content -Raw 'src/bin/Release/net10.0-windows/win-x64/StickyNote.deps.json' | ConvertFrom-Json
$runtime = ($deps.libraries.PSObject.Properties.Name |
    Where-Object { $_ -like 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64/*' } |
    Select-Object -First 1).Split('/')[1]
if (!$runtime) { throw 'Cannot determine .NET runtime version' }
Copy-Item "$packages/microsoft.netcore.app.runtime.win-x64/$runtime/LICENSE.TXT" "$dist/licenses/dotnet.txt"
Copy-Item "$packages/microsoft.netcore.app.runtime.win-x64/$runtime/THIRD-PARTY-NOTICES.TXT" "$dist/licenses/"
Copy-Item "$packages/microsoft.windowsdesktop.app.runtime.win-x64/$runtime/LICENSE" "$dist/licenses/windowsdesktop.txt"
$zip = "$root/$name.zip"
Compress-Archive -Path $dist -DestinationPath $zip -Force
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.zip" | Set-Content "$zip.sha256" -Encoding ascii
Write-Output "$zip  $hash"

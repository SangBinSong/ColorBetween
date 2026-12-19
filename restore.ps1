$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$expected = @{
    'sharpdx' = '117126040200FAAA118F1312AD5A5B1E7D067C90ABF6E726F18B6D1635216FC3'
    'sharpdx.d3dcompiler' = 'CA86D6A315FDEA7C0CC7C25299B66FA4F8DC8BAED5B7C3ED918FEC9BBABFC726'
    'sharpdx.direct3d11' = '21DEDCF8B1DDB50EA3FF81F61D45511AEC79D727D15BDA9AE45C05D5058EE219'
    'sharpdx.dxgi' = 'CB4A31BD0137EC8845B234621A690E5AB2B45830BDE0A3D27CAABC5BCED5FC97'
    'microsoft.web.webview2' = 'EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74'
}
New-Item -ItemType Directory -Force packages | Out-Null
foreach ($name in $expected.Keys) {
    $version = if ($name -eq 'microsoft.web.webview2') { '1.0.2903.40' } else { '4.2.0' }
    $zip = "packages/$name.zip"
    if (!(Test-Path -LiteralPath $zip)) {
        Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/$name/$version/$name.$version.nupkg" -OutFile $zip
    }
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $expected[$name]) {
        throw "Package checksum mismatch: $name"
    }
    Expand-Archive -LiteralPath $zip -DestinationPath "packages/$name" -Force
}

# Restore the pinned x64 WebView2 bridge for the optional YouTube view.
param([Parameter(Mandatory=$true)][string]$OutputDir)
$ErrorActionPreference='Stop'
$version='1.0.4402.50'
$hash='CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
$cache=Join-Path $PSScriptRoot 'test-output'
[void][IO.Directory]::CreateDirectory($cache)
$package=Join-Path $cache 'webview.zip'
function Get-RimlightPackageHash {
    $sha=[Security.Cryptography.SHA256]::Create()
    $file=[IO.File]::OpenRead($package)
    try { [BitConverter]::ToString($sha.ComputeHash($file)).Replace('-','') }
    finally { $file.Dispose(); $sha.Dispose() }
}
if(!(Test-Path -LiteralPath $package) -or (Get-RimlightPackageHash) -ne $hash) {
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    $client=New-Object System.Net.WebClient
    try { $client.DownloadFile("https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg",$package) }
    finally { $client.Dispose() }
}
if((Get-RimlightPackageHash) -ne $hash){throw 'WebView2 package hash mismatch.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($package)
try {
    $files=@{
        'lib/net462/Microsoft.Web.WebView2.Core.dll'='Microsoft.Web.WebView2.Core.dll'
        'lib/net462/Microsoft.Web.WebView2.Wpf.dll'='Microsoft.Web.WebView2.Wpf.dll'
        'runtimes/win-x64/native/WebView2Loader.dll'='WebView2Loader.dll'
        'LICENSE.txt'='WebView2-LICENSE.txt'
        'NOTICE.txt'='WebView2-NOTICE.txt'
    }
    foreach($item in $files.GetEnumerator()){
        $dest=Join-Path $OutputDir $item.Value
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($item.Key),$dest,$true)
    }
} finally { $zip.Dispose() }

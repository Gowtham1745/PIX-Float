# Builds the PIX Float MSIX. Run from Windows PowerShell 5.1.
#   .\build-msix.ps1          -> unsigned package (this is the one for Partner Center)
#   .\build-msix.ps1 -Sign    -> also makes a test-signed COPY for installing on this PC
param([switch]$Sign)
$ErrorActionPreference = 'Stop'

$here  = $PSScriptRoot
$root  = (Resolve-Path (Join-Path $here '..\..')).Path
$out   = Join-Path $here 'out'
$stage = Join-Path $out 'stage'

# 1. Identity values from Partner Center
$id = Get-Content (Join-Path $here 'identity.json') -Raw | ConvertFrom-Json
foreach ($f in 'IdentityName','Publisher','PublisherDisplayName','DisplayName','PackageVersion') {
    if ([string]::IsNullOrWhiteSpace($id.$f)) { throw "identity.json: '$f' is empty. See README.md." }
}
if ($id.PackageVersion -notmatch '^[1-9]\d*\.\d+\.\d+\.0$') {
    throw "PackageVersion must look like 1.4.3.0: first number not 0, last number 0."
}
$appVersion = ([xml](Get-Content (Join-Path $root 'PIX.Float.csproj') -Raw)).Project.PropertyGroup.Version
if ($appVersion -ne '0.4.3') { throw "Expected app version 0.4.3 but PIX.Float.csproj says '$appVersion'." }

# 2. Git backup tag of the current commit
$dirty = git -C $root status --porcelain --untracked-files=no
if ($LASTEXITCODE -ne 0) { throw "git failed." }
if ($dirty) { throw "You have uncommitted changes. Commit them first, then run again." }
$tag = 'backup-before-msix-' + (Get-Date -Format 'yyyyMMdd-HHmmss')
git -C $root tag $tag
if ($LASTEXITCODE -ne 0) { throw "Could not create backup tag." }
Write-Host "Backup tag: $tag"

# 3. Windows SDK tools
function Find-SdkTool($name) {
    $t = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\$name" -ErrorAction SilentlyContinue |
         Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
    if (-not $t) { throw "$name not found. Install the Windows SDK, then run again." }
    return $t.FullName
}
$makeappx = Find-SdkTool 'makeappx.exe'

# 4. Publish into a clean staging folder
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
dotnet publish (Join-Path $root 'PIX.Float.csproj') -c Release -r win-x64 --self-contained true -o $stage
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
if (-not (Test-Path (Join-Path $stage 'PIX Float.exe'))) { throw "PIX Float.exe is missing from the publish output." }

# Debug symbol files are not needed in the Store package
Get-ChildItem $stage -Filter *.pdb | Remove-Item

# 5. Manifest and logos
Copy-Item (Join-Path $here 'Assets') $stage -Recurse
$xml = Get-Content (Join-Path $here 'AppxManifest.template.xml') -Raw
foreach ($f in 'IdentityName','Publisher','PublisherDisplayName','DisplayName','PackageVersion') {
    $xml = $xml.Replace("{{$f}}", [System.Security.SecurityElement]::Escape($id.$f))
}
[IO.File]::WriteAllText((Join-Path $stage 'AppxManifest.xml'), $xml, (New-Object Text.UTF8Encoding($false)))
$check = ([xml]$xml).Package.Identity
if ($check.Name -cne $id.IdentityName -or $check.Publisher -cne $id.Publisher -or $check.Version -cne $id.PackageVersion) {
    throw "The manifest identity does not match identity.json."
}
Write-Host ("Identity: {0} | {1} | {2} | {3}" -f $check.Name, $check.Publisher, $check.Version, $check.ProcessorArchitecture)

# 6. Pack
$msix = Join-Path $out ("PIX-Float-{0}-x64.msix" -f $id.PackageVersion)
& $makeappx pack /o /h SHA256 /d $stage /p $msix
if ($LASTEXITCODE -ne 0) { throw "makeappx failed." }
Write-Host "`nSTORE PACKAGE (unsigned): $msix"

# 7. Optional test-signed copy. Never upload this one.
if ($Sign) {
    $signtool = Find-SdkTool 'signtool.exe'
    # Reuse the test certificate from an earlier run, so they do not pile up
    $cert = Get-ChildItem 'Cert:\CurrentUser\My' |
        Where-Object { $_.Subject -eq $id.Publisher -and $_.FriendlyName -eq 'PIX Float MSIX test' -and $_.NotAfter -gt (Get-Date) } |
        Select-Object -First 1
    if (-not $cert) { $cert = New-SelfSignedCertificate -Type Custom -Subject $id.Publisher -KeyUsage DigitalSignature `
        -FriendlyName 'PIX Float MSIX test' -CertStoreLocation 'Cert:\CurrentUser\My' `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}') }
    $test = $msix -replace '\.msix$', '-TESTSIGNED.msix'
    Copy-Item $msix $test -Force
    & $signtool sign /fd SHA256 /sha1 $cert.Thumbprint $test
    if ($LASTEXITCODE -ne 0) { throw "signtool failed." }
    Export-Certificate -Cert $cert -FilePath (Join-Path $out 'test.cer') | Out-Null
    Write-Host "TEST COPY: $test  (see README.md to install)"
}

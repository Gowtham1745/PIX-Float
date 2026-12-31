# Pushes, waits for the GitHub tests, then makes pix.zip
Set-Location (Split-Path $PSScriptRoot -Parent)
git push
if ($LASTEXITCODE -ne 0) { Write-Host "Push failed. Send this screen to Claude."; exit 1 }
$sha = (git rev-parse HEAD).Trim()
Write-Host "Waiting for the tests. Leave this window open (up to 40 minutes)."
$done = $false
for ($i = 0; $i -lt 80 -and -not $done; $i++) {
    Start-Sleep -Seconds 30
    git fetch -q origin
    $done = "$(git log -1 --format=%s origin/ci-results)".Contains($sha)
}
if (-not $done) { Write-Host "No results yet. Send this screen to Claude."; exit 1 }
git bundle create "$HOME\Downloads\pix.bundle" origin/main origin/cross-platform origin/ci-results
Compress-Archive "$HOME\Downloads\pix.bundle" "$HOME\Downloads\pix.zip" -Force
Write-Host "DONE. Attach pix.zip from your Downloads folder."

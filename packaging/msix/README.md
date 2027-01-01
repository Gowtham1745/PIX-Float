# PIX Float MSIX (Microsoft Store)

App version 0.4.3, Store package version 1.4.3.0, x64. Store ID: 9N9789ZP42BP.
identity.json is already filled in.

Run everything in Windows PowerShell 5.1, one step at a time.
Close the installer version of PIX Float before testing (tray icon > exit).

## 1. Check the tools (changes nothing)

    cd "C:\Gowtham_Prince\NVIDIA NEMOTRON\Pix Float"
    dotnet --version
    git status --short
    Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe"

Expect 10.0.405, only "?? packaging/", and at least one makeappx.exe.

## 2. Build

    cd "C:\Gowtham_Prince\NVIDIA NEMOTRON\Pix Float\packaging\msix"
    powershell -ExecutionPolicy Bypass -File .\build-msix.ps1 -Sign

Output, in packaging\msix\out:
- PIX-Float-1.4.3.0-x64.msix              <- for Partner Center
- PIX-Float-1.4.3.0-x64-TESTSIGNED.msix   <- for this PC only
- test.cer

## 3. Trust the test certificate (PowerShell opened as Administrator)

    Import-Certificate -FilePath "C:\Gowtham_Prince\NVIDIA NEMOTRON\Pix Float\packaging\msix\out\test.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople

## 4. Install (normal PowerShell, in packaging\msix)

    Add-AppxPackage -Path .\out\PIX-Float-1.4.3.0-x64-TESTSIGNED.msix

Before installing a rebuilt package, uninstall the old one (step 7).

## 5. Test (open PIX Float from the Start menu; check it is the packaged one)
- [ ] Starts, centred, with the right icon and name
- [ ] Local video and audio play; subtitles and queue work
- [ ] Mini mode, full screen, always on top, click-through, tray, hotkeys
- [ ] YouTube: paste a link and it plays
- [ ] YouTube: search with your API key
- [ ] Settings, history and resume position survive a restart
- [ ] YouTube works for a Windows user that never had PIX Float

WebView2 runtime check: winget list --id Microsoft.EdgeWebView2Runtime

## 6. Windows App Certification Kit
Open "Windows App Cert Kit" from the Start menu, choose the installed
PIX Float, run all tests and keep the report.

## 7. Uninstall
This also removes data the packaged app saved in its private storage.

    Get-AppxPackage -Name GowthamA.PIXFloat | Remove-AppxPackage

Check it has gone from the Start menu and that the installer version still works.
When testing is finished, remove "test" trust: run certlm.msc, open
Trusted People > Certificates, and delete the entry named
0AFD32D5-5FDA-4EA8-B298-6409B1D443D6.

## 8. Upload checklist (Partner Center)
- [ ] All tests above passed
- [ ] Packages: upload PIX-Float-1.4.3.0-x64.msix (NOT the TESTSIGNED one)
- [ ] Device family: Windows Desktop only
- [ ] runFullTrust justification, if asked:
      "PIX Float is a WPF desktop media player and needs full trust to run."
- [ ] Privacy policy link (public web page)
- [ ] Certification notes: how to test YouTube, and whether a key is needed
- [ ] Store listing text, screenshots, age rating, price and markets
- [ ] Submit yourself when ready

Passing these does not guarantee certification.

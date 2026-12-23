# WinVora 0.8.7-beta.5 – Beta-Release-Checkliste

- Projektversion: `0.8.7-beta.5`
- Installername: `WinVora-Setup-0.8.7-beta.5.exe`
- GitHub-Veröffentlichung ausdrücklich als Prerelease markieren
- Release-Build: `dotnet publish WinVora.csproj -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -o publish`
- Installer: `Packaging/WinVoraSetup.iss` anschließend mit Inno Setup kompilieren
- README, Endnutzer-Changelog und Installerdateiname auf dieselbe Version prüfen
- `scripts\Test-SelfUpdate.ps1` erfolgreich ausführen (Update aus der App heraus in einer getrennten Testfassung)
- `scripts\Test-Layout.ps1` läuft auf GitHub ohne Befund (Skalierung, Textgröße, Maus und Tastatur)
- Programm-Update, Abbruch, Deinstallation, Dateien und Verlaufsfilter manuell testen
- SHA-256-Prüfsumme des fertigen Installers für das GitHub-Release erzeugen
- `scripts\Test-PublishReadiness.ps1` für Publish und Installer erfolgreich ausführen
- Frisch-PC-/Windows-Sandbox-Matrix aus `Docs\RELEASE-QA.md` dokumentieren
- Falls Signing-Secrets konfiguriert sind: Signaturstatus von App und Installer muss `Valid` sein

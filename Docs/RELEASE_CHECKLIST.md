# WinVora 0.8.6 – Release-Checkliste

- Projektversion: `0.8.6`
- Installername: `WinVora-Setup-0.8.6.exe`
- GitHub-Veröffentlichung als reguläres Release anlegen, nicht als Prerelease
- Release-Build: `dotnet publish WinVora.csproj -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -o publish`
- Installer: `Packaging/WinVoraSetup.iss` anschließend mit Inno Setup kompilieren
- README, Endnutzer-Changelog und Installerdateiname auf dieselbe Version prüfen
- Programm-Update, Abbruch, Deinstallation, Dateien und Verlaufsfilter manuell testen
- SHA-256-Prüfsumme des fertigen Installers für das GitHub-Release erzeugen
- `scripts\Test-PublishReadiness.ps1` für Publish und Installer erfolgreich ausführen
- Frisch-PC-/Windows-Sandbox-Matrix aus `Docs\RELEASE-QA.md` dokumentieren
- Falls Signing-Secrets konfiguriert sind: Signaturstatus von App und Installer muss `Valid` sein

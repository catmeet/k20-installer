# K20 GT Installer (Open Source Signing)

This repository contains the native Windows installer for K20 GT lyrics.

## What is public
- `src/Installer.cs`
- `src/MainWindow.xaml`
- `src/device.png`
- `src/app.manifest`
- `build.ps1`

## What is NOT public
- `private.xml` (RSA private key)
- `payload.secret` (payload key seed)
- `licenses.csv`
- `*.pfx`, `*.p12`
- activation codes / customer machine codes

The installer only contains the RSA **public** key. Activation codes cannot be forged without the private key.

## Build
```powershell
.\build.ps1
```

Output: `dist\K20Setup.exe`

## Free code signing options

### Option A: Certum Open Source Code Signing
- Free for open-source projects
- Apply: https://certum.eu/od/t/code-signing-certificates
- Requires public repo and identity verification
- Sign locally:

```powershell
signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /a dist\K20Setup.exe
```

### Option B: SignPath Foundation
- Free for open-source projects
- Requires GitHub / GitLab repository
- Apply: https://signpath.org/
- Add the SignPath GitHub App, then use the workflow in `.github/workflows/sign.yml`

### Option C: SignPath.io / Azure Trusted Signing
- Paid, easier approval.

## Security note
Making the installer source public does not expose the RSA private key.
However, it does make the activation check easier to patch.
The payload is encrypted and the key is derived from a valid activation code.
This is a deterrent, not absolute DRM.

## License
Add your chosen license here (MIT / GPL-3.0 / etc.).


## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [catmeet](https://gitee.com/catmeet)
- Approvers: [catmeet](https://gitee.com/catmeet)

Privacy: This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. Optional update checks only request a public version JSON and never upload user data.

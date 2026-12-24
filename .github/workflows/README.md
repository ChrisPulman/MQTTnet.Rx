# Package signing

The release workflow [`BuildDeploy.yml`](BuildDeploy.yml) signs the NuGet packages with
[SafeSign](https://github.com/glennawatson/SafeSign) and a Certum code signing certificate in the cloud. The job `sign`
runs on Ubuntu after the job `release` has built the packages, and before the job `publish-nuget` pushes them.

## The SafeSign version

[`.config/dotnet-tools.json`](../../.config/dotnet-tools.json) pins the version, and `dotnet tool restore` installs it
from nuget.org, where a published version cannot be replaced. `BuildDeploy.yml` and `BuildOnly.yml` both read this file.
An update of the version on a branch runs the signing test of `BuildOnly.yml`.

To run the same version on your computer, use this in the repository root:

```bash
dotnet tool restore
```

```bash
dotnet safesign --help
```

## The release job

The job downloads the unsigned packages into the folder `signed` and signs them there:

1. SafeSign signs each DLL inside a package with Authenticode, and then the package itself. DLL files that already have a
   signature stay as they are. Every signature gets a timestamp from `http://time.certum.pl`.
2. `dotnet nuget verify --all --certificate-fingerprint` checks the signature of each package.
3. [`src/eng/verify-package-signatures.cs`](../../src/eng/verify-package-signatures.cs) checks that every DLL and EXE in
   the packages has a valid signature of the same certificate, with a timestamp, and was not changed afterwards.

The job uploads the packages only when all three steps pass.

The environment `release` needs these secrets. Only the signing step gets them, and SafeSign reads them by these names:

| Secret | Content |
| --- | --- |
| `CERTUM_USER_ID` | The e-mail address of the Certum SimplySign account |
| `CERTUM_OTP_URI` | The `otpauth://` address that creates the one-time codes of this account |
| `CERTUM_CERT_FINGERPRINT` | The SHA-256 fingerprint of the certificate. SafeSign selects the certificate with it, and the checks expect it. |

### If signing fails

- SafeSign gets all packages in one call, because each call logs in to Certum with a new one-time code, and Certum accepts
  a code only once. Do not call it once for each package.
- SafeSign signs the packages one after the other and stops at the first error with exit code 1. The step fails, so nothing
  is uploaded or published.
- The unsigned packages stay available as the artifact `unsigned-nuget`. Use "Re-run failed jobs" to sign them again. You
  do not need a new version.
- "HTTP 401" means that Certum rejected the login. Check `CERTUM_USER_ID` and `CERTUM_OTP_URI`. The fingerprint is not
  used before the login succeeds.

## The test without credentials

The job `package-signing` in [`BuildOnly.yml`](BuildOnly.yml) runs for every push to a branch other than `main`. It creates
a small package and a throw-away certificate, signs the package with the pinned SafeSign version, and runs the same two
checks as the release. It also confirms that the second check rejects the unsigned package.

This test does not log in to Certum, and it does not request a timestamp. Only a real run of `BuildDeploy.yml` proves
that:

- the three secrets are correct, and the login works on the runner;
- the certificate in the account has the expected fingerprint;
- Certum signs every DLL of the 24 packages within the time limit of the step;
- the timestamp server answers every request;
- nuget.org accepts the signed packages.

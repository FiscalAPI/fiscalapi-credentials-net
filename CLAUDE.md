# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

`Fiscalapi.Credentials` is a single-project .NET library (NuGet: `Fiscalapi.Credentials`) that wraps Mexican SAT cryptographic credentials — **CSD** (Certificado de Sello Digital) and **FIEL / e.firma** — so callers can sign/verify data, hash for the SAT XML mass-download service, and produce PFX (PKCS#12) bundles without shelling out to `openssl`.

Target frameworks: `net8.0;net9.0`. Root namespace: `Fiscalapi.Credentials`. See `fiscalapi-credentials.csproj` — `GeneratePackageOnBuild=True`, so every `Release` build produces a `.nupkg`. The `<Version>` element there is the single source of truth (bump it to release a new version; the CI workflow extracts it from the csproj).

## Commands

```bash
dotnet restore
dotnet build --configuration Release           # also emits the .nupkg (GeneratePackageOnBuild)
dotnet pack  --configuration Release --output ./nupkg
```

Publishing is handled by `.github/workflows/CICD.yml` (manual `workflow_dispatch`), which reads the version from the csproj and pushes to nuget.org with Trusted Publishing (OIDC via `NuGet/login`, no API key secret).

Tests live in `tests/Fiscalapi.Credentials.Tests` (xUnit, `net10.0`), excluded from the library by `DefaultItemExcludes`:

```bash
dotnet test tests/Fiscalapi.Credentials.Tests/Fiscalapi.Credentials.Tests.csproj
```

`Fixtures/OriginalStrings` holds the cadena original that the published 4.0.469 produced for each CFDI in `Fixtures/Cfdi`; the output of `GetOriginalStringByXmlString` must stay byte-identical to it. `Fixtures/Signatures` holds the SHA-256 of the 1 000 SHA256 and 1 000 SHA1 signatures (and of both PEMs) that 4.0.469 produced with the SAT test CSD in `Fixtures/Csd` (password in `CsdFixtures`); signatures must stay byte-identical too.

## Architecture

The public API is three cooperating classes in `Core/`, backed by small helpers in `Common/`.

- **`Certificate`** (`Core/Certificate.cs`) — wraps a `.cer` (X.509 DER) supplied as a base64 string. Internally builds an `X509Certificate2` on construction and exposes SAT-relevant metadata (`Rfc`, `Organization`, `SerialNumber`, `CertificateNumber`, `ValidFrom`/`ValidTo`, `IsFiel()`, `IsValid()`). Also converts DER → PEM via `GetPemRepresentation()`.
- **`PrivateKey`** (`Core/PrivateKey.cs`) — wraps a `.key` (PKCS#8 DER) plus its password. The constructor decrypts and imports it once into `RsaPrivateKey` (a wrong password throws there). Handles DER → PEM conversion and low-level `SignData` / `VerifyData` using a caller-provided `HashAlgorithmName` and `RSASignaturePadding`. `IDisposable`: disposing releases `RsaPrivateKey`.
- **`Credential`** (`Core/Credential.cs`) — composes `ICertificate` + `IPrivateKey` and signs with the `RSA` the `PrivateKey` already imported: building it does **not** export the key to PEM and re-import it. The constructor only checks that the key is the certificate's pair (on a mismatch it calls `X509Certificate2.CreateFromPem`, so the exception is the one 4.0.469 threw). `PemPrivateKey` is computed on first read and cached; the certificate joined to the key is built with `CreateFromPem` on the first `CreatePFX()`. `IDisposable`: disposing also disposes the `PrivateKey` passed in, and afterwards `SignData`, `VerifyData`, `CreatePFX` and `PemPrivateKey` throw `ObjectDisposedException`. The `CredentialType` (Csd vs Fiel) is derived from the certificate, not stored.

Always program against the interfaces (`ICertificate`, `IPrivateKey`, `ICredential`) — the README and public surface are built around them.

### Signature algorithm is instance state (thread-safety invariant)

`Credential.SignatureAlgorithm` and `Credential.SignaturePadding` are **per-instance** properties, defaulting to `SHA256` + `Pkcs1`. Commit `fb11729` deliberately moved these off of a static `CredentialSettings` to avoid cross-thread mutation. Do **not** reintroduce static signature state. Use the fluent helpers to switch modes:

- `ConfigureAlgorithmForInvoicing()` → `SHA256` (CFDI sealing).
- `ConfigureAlgorithmForXmlDownloader()` → `SHA1` (SAT mass-download service).

Note a quirk: `CreateHash` / `VerifyHash` are hard-coded to `SHA1` regardless of `SignatureAlgorithm`. If you need a SHA256 hash, don't assume `ConfigureAlgorithmForInvoicing()` changes hashing behavior.

### `CredentialSettings.OriginalStringPath` (the one remaining static)

`GetOriginalStringByXmlString` transforms a CFDI XML into its "cadena original" via `XslCompiledTransform`. The XSLT file path is read from the static `CredentialSettings.OriginalStringPath` — callers must set this once at startup (e.g. to the SAT-provided `cadenaoriginal_4_0.xslt`). It is intentionally static because the XSLT is a deployment artifact, not per-request state. `Common/CompiledStylesheets` compiles each stylesheet location once per process (with `EnableDocumentFunction`) and shares the `XslCompiledTransform` across threads, which is thread safe once loaded; a failed load is not cached.

### Input format convention

Throughout the API, `.cer` and `.key` bytes are passed as **base64 strings**, not byte arrays or file paths. `Certificate.PlainBase64` and `PrivateKey.PlainBase64` preserve the original base64 so credentials can be round-tripped through a database without re-reading the files.

## Conventions

- Code and comments are a mix of Spanish (README, user-facing docs) and English (XML doc comments, identifiers). Match the surrounding file — don't translate one into the other mid-file.
- `Common/HelpersToVerify.cs` is entirely commented-out legacy Chilkat code kept for historical reference; don't "clean it up" unless the user asks.
- The README is packed into the NuGet (`<PackageReadmeFile>README.md</PackageReadmeFile>`), so README edits ship to NuGet consumers on the next release.

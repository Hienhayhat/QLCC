---
trigger: always_on
description: Build target, test standards, .editorconfig compliance, and repository hygiene for QLCC.
---

# Build, Testing & Repository Hygiene

1. **Canonical Solution & Project**:
   - Always build and test against `QLCC/ApartmentManager.sln` (which references `QLCC/ApartmentManager/ApartmentManager.csproj` and `QLCC/ApartmentManager.Tests/ApartmentManager.Tests.csproj`).
   - Do NOT edit or build the stray root `QLCC/ApartmentManager.csproj` file.

2. **Testing Standards**:
   - All `BLL` tests in `ApartmentManager.Tests` MUST assert actual outcomes (`result.success`, returned counts, validation messages) using xUnit / `FluentAssertions` rather than only `Assert.NotNull(result)`.
   - Separate pure unit tests (no SQL Server dependency) from DB integration tests (`DALIntegrationTests*`).

3. **Formatting & Clean Workspace**:
   - Follow `QLCC/.editorconfig`: UTF-8 encoding, CRLF line endings for `*.cs`, final newline.
   - Never commit or leave behind temporary build/test directories (`tmp_build/`, `tmp_dotnet_home/`, `.dotnet-home/`), ad-hoc `fix-usings*.ps1` scripts, or debug output dumps (`Output-Debug.txt`).

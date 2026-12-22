---
name: qlcc-repo-cleanup
description: >-
  Use this skill when cleaning up duplicate project files, unused NuGet packages,
  temporary build folders, or debug artifacts in the QLCC repository.
---

# QLCC Repository Cleanup Workflow

## 1. Verify Canonical Build First
- Run `dotnet build QLCC/ApartmentManager.sln` and `dotnet test QLCC/ApartmentManager.sln` to record a clean baseline before removing anything.

## 2. Remove Duplicate & Stray Files
- Confirm `QLCC/ApartmentManager.sln` only references `ApartmentManager\ApartmentManager.csproj` and `ApartmentManager.Tests\ApartmentManager.Tests.csproj`.
- Archive or remove the stray root `QLCC/ApartmentManager.csproj` after verifying nothing references it.
- Clean up temporary directories and one-off scripts if no longer needed:
  - `QLCC/tmp_build/`
  - `QLCC/tmp_dotnet_home/`
  - `QLCC/.dotnet-home/`
  - `QLCC/fix-usings*.ps1`
  - `QLCC/Output-Debug.txt`
- Ensure `QLCC/.gitignore` excludes `tmp_build/`, `tmp_dotnet_home/`, `.dotnet-home/`, `bin/`, `obj/`, and `*.log`.

## 3. Consolidate PDF Dependencies
- Check usages of `itext7` vs `QuestPDF` across `QLCC/ApartmentManager/`.
- Standardize on `QuestPDF` and remove `itext7` from `QLCC/ApartmentManager/ApartmentManager.csproj` once all PDF exports use `QuestPDF`.

## 4. Re-Verify
- Run `dotnet clean QLCC/ApartmentManager.sln` followed by `dotnet build QLCC/ApartmentManager.sln` and `dotnet test QLCC/ApartmentManager.sln`.

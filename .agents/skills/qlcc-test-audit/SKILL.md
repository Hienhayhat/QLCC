---
name: qlcc-test-audit
description: >-
  Use this skill when running tests, adding unit tests, or auditing weak assertions
  in QLCC ApartmentManager.Tests.
---

# QLCC Test Runner & Audit Workflow

## 1. Run Existing Tests
- Execute unit tests via the canonical solution:
  `dotnet test QLCC/ApartmentManager.sln --verbosity normal`
- To isolate pure validation/unit tests from SQL Server integration tests, filter by class/fully-qualified name (e.g., `--filter "FullyQualifiedName~ValidationHelperTests"` or exclude `DALIntegrationTests`).

## 2. Audit & Strengthen Weak Tests
- Search `QLCC/ApartmentManager.Tests/*.cs` for placeholder assertions such as `Assert.NotNull(result)` without checking `result.success` or `result.message`.
- Replace them with explicit assertions using xUnit or `FluentAssertions` (e.g., `result.success.Should().BeFalse();`).
- Ensure invalid-input BLL tests fail at validation before touching `DAL`/SQL Server.

## 3. Coverage Check (Optional)
- Run with coverlet:
  `dotnet test QLCC/ApartmentManager.sln --collect:"XPlat Code Coverage"`

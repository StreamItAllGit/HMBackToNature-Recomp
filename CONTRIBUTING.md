# Contributing

Contributions are welcome, including bug reports, clean-room tooling fixes, synthetic test coverage, and documentation improvements.

## Ways to Contribute

- **Bug Reports:** Open an issue with your OS, `.NET 8.0` runtime version, active renderer backend, reproduction steps, and relevant runtime/installer logs.
- **Pull Requests:** Keep changes focused on a single cohesive fix or scoped milestone item, obey existing file modularization limits, and include synthetic unit tests with zero warnings.
- **Documentation:** Clarifications to end-user setup instructions, CLI documentation, and architecture notes are always appreciated.

## Dev Setup & Running Tests

```powershell
git clone https://github.com/StreamItAllGit/HMBackToNature-Recomp.git
cd HMBackToNature-Recomp
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
```

*(All repository tests run cleanly with zero retail disc files required.)*

## Pull Request Checklist

- [ ] All unit tests pass in `Release` (`Debug` as well for UI/automation changes) with `/p:TreatWarningsAsErrors=true` and zero warnings.
- [ ] Changes stay within the active milestone scope and preserve pure simulation rules (no gameplay balance, stamina, clock, rucksack, or RNG alterations).
- [ ] User-facing changes are summarized in concise plain English inside `CHANGELOG.md` under `[Unreleased]`.

## Clean-Room Rules

- **No Copyrighted Material:** Never commit, upload, or attach retail game binaries, disc/ROM images, BIOS dumps, extracted textures/audio, `.gpr` databases, or pre-generated retail game code (`*.g.cs` / `*.Generated.dll`).
- **No Raw Disassembly or Retail Strings:** Do not paste copyrighted retail game text or raw proprietary disassembly into issues, discussions, or pull requests.
- **Zero Commercial Trademarks in Public Copy:** Keep all clean-room identifiers aligned with the coded naming table and leave trademark notices solely inside `README.md` `## License & Legal`.

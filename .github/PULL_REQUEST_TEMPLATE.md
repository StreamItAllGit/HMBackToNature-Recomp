## Summary
- Describe what changed and why.

## Verification
- [ ] `$env:APP_ISOLATED_TEST = "1"`
- [ ] `dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true` (`0` warnings)
- [ ] `dotnet test Dev\HMBackToNatureRecomp.slnx -c Debug /p:TreatWarningsAsErrors=true` (`0` warnings)
- [ ] Pure simulation rules preserved (no gameplay balance, stamina, clock, rucksack, or RNG alterations)
- [ ] Zero copyrighted ROM/disc/BIOS files, PII paths, or Release `Foundation.Automation` references introduced

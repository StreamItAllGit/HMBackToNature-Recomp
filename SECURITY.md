# Security Policy

## Supported Versions

| Version | Supported | Notes |
| :--- | :--- | :--- |
| `0.5.x` | Yes | Current `v0.5.0` Enhanced RC mainline |
| `0.4.x` | No | Upgrade to `0.5.x` |
| `0.3.x` | No | Upgrade to `0.5.x` |
| `0.2.x` | No | Upgrade to `0.5.x` |
| `0.1.x` | No | Upgrade to `0.5.x` |

## Security Boundaries

- **Path & Data Isolation:** Runtime execution and test verification honor explicit `--data-dir`, `--config`, and `--log-dir` overrides and fail closed on isolated test boundary escapes.
- **Release Automation Containment:** `Release` binaries exclude UI automation test hooks (`ExitCode = 2` on `--automation-port`) and never modify host startup entries (`AllowAutoStart = false`).
- **No Secrets in Repo:** API tokens, webhook URLs, personal local paths, and workstation configuration files are never committed or shipped in release packages.
- **Clean-Room Boundaries (No Copyrighted Assets):** Zero retail binaries, disc images, system BIOS dumps, extracted retail textures/audio, Ghidra databases, or pre-generated retail game code (`*.g.cs` / `*.Generated.dll`) are stored or distributed here.

## Reporting a Vulnerability

Please **do not** open a public issue for suspected security vulnerabilities, containment bypasses, or accidental asset leakage.

1. Report privately via GitHub **Security Advisories** (`Report a vulnerability` on the repository Security tab).
2. Include the affected component, version, reproduction steps, and expected vs. actual behavior.
3. Maintainers acknowledge reports within **72 hours** and coordinate remediation before public disclosure.

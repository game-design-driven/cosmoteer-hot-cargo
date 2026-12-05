# Plan: the PC transport on the kitshn exec ops

Design:
- `pc` in `scripts/pc.sh` calls `kitshn op exec.call` and `exec.run` on the PC's place card, as the agent's thread.
- Each call runs `PS_PC_RUN` on the PC. It starts the script in its own `powershell.exe -EncodedCommand` with stdin, stdout and stderr redirected, and exits with the script's exit code.
- stdin goes up gzipped and base64-encoded, in parts of 256 KiB (`PS_PC_APPEND`). The last part goes with the run call.
- stdout up to 128 KiB comes in the answer. More stays on the PC, and `exec.run` streams it (`PS_PC_FETCH`). pc checks the size and SHA-256.
- A kitshn refusal or approval wait exits with 3. `pc-suite.sh` reads the exit code, not T3's old text.

Steps:
- [x] `pc` on the kitshn ops
- [x] `pc-suite.sh`, `autotest-lib.sh`: exit code 3 from `pc`
- [x] `scripts/test-pc-suite.sh` with a kitshn stand-in
- [x] Docs and skills
- [ ] Check the PowerShell side with pwsh on the Mac
- [ ] PC proof (the coordinator runs it: this agent thread has no kitshn identity)

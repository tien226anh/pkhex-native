# Open questions: 003-feat-pkhex-features

No question blocks the plan. The user confirmed these defaults by approving the spec and plan on 2026-12-30.

| # | Question | Why it matters | Default used | Answered on |
|---|---|---|---|---|
| Q1 | Does "all features" include obscure per-game editors? | About half of the PKHeX screen code to port (24,000 of 48,000 lines) | Yes, but after the common features, so work can stop early | 2026-12-30 |
| Q2 | May sprites be used? | Nintendo artwork; matters if the app is published | Downloaded at build time, never committed; the app works without them | 2026-12-30 |
| Q3 | May a save be overwritten in place? | Risk of losing a save | Desktop only, after confirmation, with a backup. Elsewhere, always export | 2026-12-30 |
| Q4 | Two new C# packages? | The constitution requires approval | QRCoder (makes QR codes, also used by PKHeX) and ZXing.Net (reads them on the device) | 2026-12-30 |

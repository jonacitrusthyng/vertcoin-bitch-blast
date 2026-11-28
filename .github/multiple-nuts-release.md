Multiple Nuts 🥜 adds simultaneous multi-GPU mining to Bitch Blast for Windows x64. CUDA and OpenCL cards can share one session. The dashboard shows their combined hashrate and the number of cards reporting. Auto mode pauses the whole session for local AI.

**Try it on your rig**

1. Close Bitch Blast, extract the Windows x64 ZIP into a fresh folder, and open `VertcoinBitchBlast.exe`. Existing v0.5.0 settings and prepared miner data carry over.
2. Open **Settings → Scan GPUs**. Under **Multiple Nuts 🥜**, check the cards you want and click **Save settings**.
3. Click **Test selected GPUs offline**. Each selected card must report a positive hashrate for the test to pass. To mine with those cards, open **Blast deck** and start mining.

This unsigned field-test build passed the automated checks on Windows x64. Testing with physical GPUs on Windows is pending. The release includes SHA-256 checksums and a source patch.

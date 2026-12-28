# Board Box WebGL menu timings

28 December 2026 · The baseline used the same six paintings with a static frame. The animated build adds four stage effects and limits each crossfade to two paintings.

Local Chrome on Windows, Intel UHD Graphics 770 via ANGLE D3D11. Unity 6000.6.6f1 WebGL release build. The local server supplied the Unity build files decompressed. Measurements start after loading and profile entry. The browser records the first WebGL drawElements call per distinct document timeline frame. These numbers measure draw submission cadence. They cannot guarantee display presentation time or performance on a phone.

| Resolution and run | Frames | Avg FPS | P95 ms | P99 ms | Max ms |
|---|---:|---:|---:|---:|---:|
| 720p baseline idle | 1082 | 180.0 | 6.2 | 6.5 | 7.0 |
| 720p baseline normal | 1544 | 179.9 | 6.2 | 6.9 | 14.3 |
| 720p baseline rapid | 816 | 175.5 | 7.1 | 8.8 | 9.9 |
| 720p animated idle | 1080 | 180.0 | 6.3 | 6.6 | 7.6 |
| 720p animated normal | 1545 | 180.1 | 6.3 | 6.8 | 13.6 |
| 720p animated rapid | 839 | 180.0 | 6.4 | 7.3 | 8.1 |
| 1080p animated normal | 1080 | 126.0 | 11.7 | 20.3 | 51.1 |
| 1080p animated rapid | 640 | 137.9 | 8.8 | 9.6 | 11.2 |
| 1080p repeat normal | 935 | 109.3 | 15.7 | 22.8 | 27.8 |
| 1080p warmed normal | 1868 | 141.3 | 8.4 | 9.1 | 11.9 |
| 1080p repeat rapid | 640 | 137.0 | 8.8 | 9.6 | 10.3 |

Normal runs clicked the next arrow 11 times with a 710 ms wait between clicks, or 17 times for the warmed pass. Rapid runs clicked 25 times with a 115 ms wait. Button presses lasted 45 ms. Screenshots were taken outside measurement windows. One interval exceeded 50 ms in the first 1080p normal run. The initial 1080p calibration missed the arrow and is excluded. No physical mobile device was tested.

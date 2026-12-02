# Tutorial soft focus

`Assets/Resources/UI/TutorialOverlay.prefab` now uses `Assets/TutorialFocusMask.mat` and its referenced shader. Office, Player_Home and Endday_Cutscene inherit the prefab material without scene overrides.

Select the TutorialOverlay component inside the prefab:

- **Focus Corner Radius:** 12 Canvas units by default; clamped to half the smaller opening dimension. Set 0 for square corners.
- **Focus Feather:** 18 Canvas units by default; smooth transition outside the rounded clear region. Set 0 for a hard edge.
- Existing **Review Mask Color** controls explanation/SelectClean darkness. Existing Graphic Color controls other steps. Per-step Padding is unchanged.

Four solid strips surround a local SDF quad. UV0 carries local distance/half extents; progress rings use zero UV0 and bypass the SDF. No extra Canvas channels, textures, blur passes or runtime RenderTextures. Each active overlay owns one final UI material clone, preserving parent stencil state; disabling/destroying releases it. Canvas scaling applies equally to radius, feather and opening, independently of aspect ratio. Touch still uses the original rectangular opening and existing review/reading rules.

Full production runtime compiled successfully with current Unity/compiler references; only an existing AdMob obsolete API warning. Native Unity 6000.3.9f1 render, lifecycle and interaction checks passed in isolated Edit Mode and Play Mode. See Validation.txt and PNGs. Tests cover wide/tall/tiny/screen-edge openings, feather gradients, radius clamping, zero softness, hold ring colors, touch blocking, reading exception, Next, reopen, material release and Inspector changes. No player profile or gameplay service is loaded. Full Office tutorial and Android GPU/device performance have not been tested.

The retained focused regression suite is intended for future changes to this shader/UI component. Run PrepareValidation.py from this folder with Python, then launch Unity 6000.3.9f1 with `-batchmode -projectPath <project>/Library/TutorialSoftFocusValidation -executeMethod ValidateSoftFocus.Run -logFile <log path>` (keep graphics enabled). The fixture starts Play Mode automatically and exits after both stages. Its dependencies are the production TutorialOverlay and ScreenSafeArea sources, production material/shader and local uGUI package. Tutorial data types are stubbed, not gameplay flow.

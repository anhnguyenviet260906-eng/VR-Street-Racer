# VR Street Racer — Đồ án Thực tế ảo Đa nền tảng (Unity 6000.7 LTS)

- **Sinh viên thực hiện:** Nguyễn Việt Anh (`2924111204` — Lớp `TH29.11`)
- **Giảng viên hướng dẫn:** Lê Huy
- **Môn học:** Tương tác giữa các đối tượng trong Môi trường ảo
- **Công nghệ:** Unity `6000.7.0f1` (URP `17.7`, OpenXR `1.19`, XR Interaction Toolkit `3.7.0`)

## Cấu trúc mã nguồn chính (`Assets/_Project/Scripts`)
- `Editor/VRacingSceneBuilder.cs`: Tự động dựng scene `VRRacingMain.unity`, đường đua Catmull-Rom 100 điểm, thành phố đêm, 8 xe, nhân vật, NPC và cấu hình build Android APK.
- `Runtime/Core/`: `GameModeManager.cs`, `DesktopVRHelperHUD.cs`, `ProceduralSfx.cs`, `Haptics.cs`.
- `Runtime/Player/`: `PlayerCharacterController.cs` (Third-Person + 2-Bone Arm IK), `ThirdPersonFirstPersonCamera.cs`.
- `Runtime/Vehicle/`: `CarController.cs`, `CarDoor.cs`, `VehicleEntryExit.cs`, `VRSteeringWheel.cs`, `VehicleInput.cs`, `DashboardUI.cs`, `EngineAudio.cs`.
- `Runtime/Interaction/`: `CockpitButton3D.cs`, `BoostPad.cs`, `BoostPickup.cs`, `TrackObstacle.cs`.
- `Runtime/Race/` & `Runtime/NPC/`: `RaceManager.cs`, `LapManager.cs`, `Checkpoint.cs`, `AICarController.cs`, `RaceMinimapWidget.cs`, `PitCrewNPC.cs`.
- `Runtime/Mobile/`: `MobileTouchHUD.cs`, `MobileInputBridge.cs`.

## Hướng dẫn mở lại dự án
1. Mở thư mục dự án bằng **Unity 6000.7.0f1** (Unity tự tải lại gói từ `Packages/manifest.json`).
2. Vào menu **VR Racing -> 1. Build Full Realistic Scene (And Open)** và nhấn **Play**.
3. Nhấn **F9** trên PC để bật/tắt **XR Interaction Simulator**.

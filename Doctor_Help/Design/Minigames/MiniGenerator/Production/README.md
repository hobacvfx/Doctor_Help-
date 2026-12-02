# Mini Generator — bộ asset và handoff

Bộ art đã được tích hợp vào gameplay Mini Generator ngày 2026-12-02. Wrapper là `Assets/Prefabs/Minigames/MiniGeneratorMinigame.prefab`, instance đóng sẵn trong Player_Home; Use gắn vào đúng máy mini người dùng đã đặt. Mẫu là ảnh người dùng chốt ở `../ApprovedOriginal_Reference.png`; nút đỏ Released lồi rõ như nút xanh.

[Prompt triển khai](../CLAUDE_CODE_PROMPT.md) lưu yêu cầu gốc. Xem [kết quả triển khai và kiểm chứng](../Implementation/README.md) cùng mục Mini Generator trong AGENTS.md để biết trạng thái hiện tại; không cần chạy lại setup.

## Asset mới

- `Assets/Art/Minigames/MiniGenerator/`: 11 PNG + meta, không có bản sao UI cũ.
- `Background_Metal.png`: 1152×1536, nền kim loại sạch đã bỏ máy/nút/chữ; bố cục 3:4, giữa giữ vùng crop điện thoại.
- `Gauge_Frame.png`: 384×528, vỏ đồng hồ alpha thật, hai cửa sổ trống, 4 ô nhãn/số để trống. Huy hiệu sét/đồng hồ là chi tiết vẽ của máy.
- `Button_Copper_{Released,Pressed}.png`, `Button_Teal_{Released,Pressed}.png`: 256×256. Hai Normal đều lồi; Pressed lún. Mỗi cặp cùng alpha/pivot và vòng đế ngoài giống pixel, đổi sprite không nhảy vị trí.
- `Fill_Power_Amber.png` 128×512, `Fill_Time_Teal.png` 64×512, `Well_Dark.png` 128×512: texture riêng, opaque full rectangle, pivot BottomCenter. Dùng Tiled/crop giữ nét hatch; không scale cả thanh.
- `Mask_Power_Window.png` 128×312 và `Mask_Time_Window.png` 72×308: alpha mask tùy chọn được dẫn xuất từ chính cửa sổ của Frame, có tọa độ trong ArtLayout.
- `Assets/Prefabs/Minigames/MiniGeneratorConsole_Art.prefab`: chỉ renderers, collider nút và mốc đặt chữ; không UI/MonoBehaviour gameplay. Nền, vỏ, backing và fill đã xếp lớp. Mặc định Power 0/disabled, Time đầy.

PNG chia hết cho 4; alpha sát hình có gutter; FullRect sprite, no mipmaps, Android/iPhone ASTC6×6 cho art và ASTC4×4 cho mask. Máy mini đặt trong phòng vẫn là prefab có sẵn `Assets/Art/Props/MiniGenerator/MiniGenerator_Side.prefab`, không phải prefab console fullscreen.

Renderer tham chiếu material `Sprite-Unlit-Default.mat` có sẵn trong package URP; SpriteMask dùng material built-in Unity. Không có material UI hoặc shader riêng bị chép sang bộ asset.

## Dữ liệu và UI dùng lại

`ArtLayout.json` chứa world size/camera gợi ý, vị trí, fullSizeLocal của fill, đường dẫn renderer/anchor, state sprite và GUID. `AssetManifest.json` có kích thước, alpha, hash và đăng ký trạng thái nút. `GameplayDefaults.json` lưu thông số đã chốt để tham khảo khi expose Inspector.

`ReuseUIReferences.json` liệt kê asset hiện có cùng GUID/hash và các field nối UI trong Dart. Exit/reward đã tách thành `MinigameExitButton.prefab` và `MinigameRewardPopup.prefab`; Dart và Mini Generator đều dùng nested instance của hai prefab này. Không có PNG/font/Headbar/popup UI nào được copy vào folder art mới.

Tái dùng Headbar, Exit, PopupActionButton/HomeShopButton, font OldStandardTT-Bold, icon điện, puff và popup/Claim của Dart. Số thưởng biến thiên dùng icon điện trống + Text, không dùng thẻ vẽ sẵn số 100. Không có tiêu đề MINI GENERATOR, chữ +1/+2 hoặc hint trắng ở đáy; tutorial để sau.

## Kiểm tra đã làm

`AssetValidation.txt`: native Unity 6000.3.9f1 import/reload prefab, ASTC Android/iPhone, no mipmaps, kích thước chia hết 4, 2 cửa sổ alpha độc lập, 2 collider, không UI/gameplay script trong art prefab. `AssetManifest.json` xác nhận mỗi cặp nút có alpha giống nhau và vòng đế giữ nguyên pixel ngoài vùng nắp.

Ảnh render từ chính các asset tách: `Phone_ReadyArt.png`, `Phone_PressedArt.png`, `Tablet_ReadyArt.png`, `TallPhone_IdleArt.png`. Chữ và Headbar/Exit trong ảnh là các lớp ghép để QA, tham chiếu UI gốc; không có trong art prefab hoặc background. Đây là render tĩnh, không phải kiểm thử tương tác/timer/thưởng/save hoặc hiệu năng Android. Không dùng save thật.

`Sources/` và `Inputs/` giữ ảnh nguồn/crop để đối chiếu; `ArtPrompts.txt` giữ prompt imagegen. Không dùng ảnh sheet/source/concept thay cho sprite production đã tách.

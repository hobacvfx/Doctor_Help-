# Mini Generator — triển khai 2026-12-02

Player_Home có Use trên đúng máy mini đã được đặt trong phòng. Bấm Use mở wrapper `Assets/Prefabs/Minigames/MiniGeneratorMinigame.prefab`; đóng trả lại Home. Không cần chạy menu setup.

Giữ logic lượt thuần của bản bàn giao, sửa lỗi Unity fake-null khi tạo component, nhận diện máy đã đặt bằng sprite thay vì chỉ tìm prefab, bỏ máy sinh trùng và gắn Use theo máy gốc. Bổ sung khóa/khôi phục movement, nhả nút khi mở Settings, puff bằng UI và cập nhật chữ theo CanvasScaler để không lệch khi đổi tỷ lệ màn hình. Exit/reward của Dart đã tách thành hai shared prefab; Headbar/font/skin/icon/art cũ tiếp tục dùng trực tiếp.

Thông số chỉnh trong component MiniGeneratorMinigame trên wrapper: thời gian lượt, khoảng hao/mức hao, gain tap đầu/cùng nút/đổi nút và giới hạn Power. Mặc định 5 giây, hao 1 mỗi 0,4 giây, gain 1/1/2, Power 0–100. Chỉ credit lúc hết lượt, Claim chỉ trình bày; thoát giữa lượt hủy phần chưa chốt.

## Kiểm chứng

- `EditModeValidation.txt`: 18 bài logic chạy trong Unity 6000.3.9f1; không dùng save thật. Bộ hồi quy giữ trong `Assets/Scripts/Editor/MiniGeneratorTests.cs`.
- `PlayModeValidation.txt`: 43/43 kiểm tra với prefab/runtime thật, chuột và hai touch mô phỏng qua InputSystem, giữ/thả ngoài, Settings/focus, deadline/hao/thưởng một lần, modal/Claim, hủy/đóng/mở lại, +0, autosave preview và regression Dart.
- `HomePlayModeValidation.txt`: 8/8 kiểm tra trong bản sao scene Player_Home thật, profile và BasementDefenseService trên preview riêng; hoàn tất cover chuyển scene bằng SceneTransitionFade.Clear như khi scene đã tải xong, rồi input thật qua InputSystem vào Use/Exit. Kiểm tra player/camera/Canvas trở lại trạng thái trước. Đây không phải bài kiểm tra toàn bộ DailyGameLoop.
- Ảnh Phone/TallPhone/Tablet từ prefab gameplay ở 540×960, 540×1170, 768×1024; kiểm tra vị trí cả bốn readout trên plaque. `Home_Station.png` kiểm tra máy gốc/nút Use, không còn bản trùng.
- `VerifiedFiles.json`: hash và đối chiếu scene/prefab production với bản đã kiểm chứng; source runtime chỉ bỏ thuộc tính bootstrap tự động trong project test để không khởi động service/save thật.

Chưa chạy trên thiết bị Android thật hoặc đo hiệu năng mobile. Touch trong báo cáo là sự kiện mô phỏng qua InputSystem, không phải ngón tay trên thiết bị.

Tool migration và bridge Editor một lần đã xóa khỏi Assets. Bản sao scene trước thay đổi nằm trong Library/MiniGeneratorCompletion để phục hồi nếu cần. Không chỉnh YAML bằng fileID đoán, không đổi art được duyệt, không sửa cơ chế điện thụ động hay flow ngày/Dinner.

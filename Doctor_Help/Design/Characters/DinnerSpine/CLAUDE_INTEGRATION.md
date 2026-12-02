# Nối hai actor Spine vào Dinner — phần giao Claude

**Cập nhật tích hợp 2026-12-01:** đã nối hai variant trong `DiningRoom` và `DinnerSceneView`. Food drop chỉ tiêu đồ/cập nhật stat như runtime hiện tại; animation chỉ chạy sau End day lưu thành công. View chụp món ăn trước checkpoint, ẩn UI, chạy Eat → Chew cho người có thức ăn trong 3 giây rồi fade/lời dẫn; không có thức ăn thì fade ngay. Không cộng stat từ Spine event. Kiểm chứng mới ở `Design/DinnerRuntime/Ending/Validation.txt`. Các mục giao việc bên dưới là lịch sử trước yêu cầu mới này; không áp dụng hướng dẫn chạy Eat lúc drop hoặc bỏ chờ End day.

Asset mới đã làm độc lập trong khi bạn code. Đọc AGENTS.md hiện tại và code runtime mới nhất của bạn; tài liệu này chỉ yêu cầu nối presentation, không đảo các quyết định gameplay/save đã chốt sau handoff cũ.

## Asset/API

- Player: `Assets/Prefabs/DinnerSpine/Player_avatar_Dinner.prefab`.
- Wife: `Assets/Prefabs/DinnerSpine/Receptionist_Dinner.prefab`.
- `DoctorHelp.DinnerSpinePresentation.DinnerSpineActor` trên root cả hai.
- `bool TryPlayEat()`: từ chối nếu đang ăn, tự Eat→Chew3lượt→Idle.
- `void PlayIdle()`: dừng/reset presentation; không thay profile.
- `void PlayChewLoop()`: nhai riêng, lặp đến PlayIdle.
- `bool BindReceptionistAppearance(GameObject equippedVisualPrefab)`: giữ ngoại hình lễ tân equip trong cùng variant vợ, có fallback ngoại hình Lv0 sẵn trong prefab. Truyền in-world visual đã chọn, không card shop, không variant Dinner.
- `BiteReached`, `EatingFinished`, `IsEating`: hook/trạng thái presentation. Không có transaction hoặc event kết ngày trong component.

## Cập nhật revision4: parent và hiển thị

Prefab đã đưa Dinner Spine vào All; BindReceptionistAppearance tự chuyển rig vào All của visual mới trước khi ẩn/xóa bản cũ. Giữ Idle chạy qua DinnerIdle override riêng; không reparent rig ra root actor, không disable Animator trên All. Physics/movement ngoài Dinner vẫn bị khóa.

PlayIdle và trạng thái ban đầu chỉ hiện miệng gốc, ẩn toàn bộ tay/miệng Spine; TryPlayEat/PlayChewLoop tự đổi hiển thị và trả lại khi hoàn tất. Không tự bật/tắt original mouth hoặc MeshRenderer ở code HUD/scene. Miệng vợ lúc ăn đã hạ0,08và nhỏ10%, thìa theo cùng vị trí. Các API/giao dịch không đổi.

## (Lịch sử) Cập nhật animation revision2

API và GUID giữ nguyên. Eat nay2,5giây, bite ở1,25giây, Chew0,8giây/lượt và luôn khép miệng. Revision3 đã bỏ hai cục má; jaw_motion + phần head split tự xử lý cằm/hàm co giãn nhẹ, không kéo mắt/mũi/miệng. Không cần thêm callback gameplay cho hàm. Không hardcode thời lượng cũ1,6giây hoặc thời điểm bite cũ; tiếp tục dùng Spine event/Complete. Dữ liệu rig đã sửa wrap góc và quỹ đạo cong/easing; không cần thêm IK runtime hoặc code tự kéo tay.

## Các chỉnh sửa cần bạn làm trong phần file đang sở hữu

1. Trong DiningRoom production, đổi reference `DinnerSceneView.playerPrefab` sang Player_avatar_Dinner, giữ Player_Pos và cách mirror hiện tại. Thêm reference Inspector cho variant vợ. Không sửa Player_avatar gốc hoặc equippedVisual trong catalog cửa hàng để tránh các scene khác cũng chuyển sang Dinner.
2. Khi spawn vợ, vẫn chọn `WifeVisual(profile, out level)` theo level/equip như hiện tại. Spawn Receptionist_Dinner dưới Wife_Pos, sau đó gọi BindReceptionistAppearance(visual). Khi level đổi, cập nhật đúng bản sao ngoại hình hoặc respawn variant; không instantiate thêm visual gốc bên cạnh gây actor đôi. Hướng mặt, scale và SortingGroup5 vẫn để scene kiểm soát. Nội bộ Spine render tay/miệng ở sorting20 trong group actor, bàn25/tiền cảnh30 vẫn che phần dưới.
3. Gắn callback presentation sau khi `profile.TryConsumeDinnerSupply(...)` thành công và `slot.Accepts == DinnerSupplyKind.Food`. Bản code đọc lúc bàn giao nằm ở `DinnerHud.Drop`; nếu bạn đã đổi tên, dùng nơi commit thành công tương đương. Chuyển `slot.Member` sang actor Player/Wife đúng người và gọi TryPlayEat. Không phát khi drag thất bại, hết đồ, slot đã ăn, mua item, bind HUD, resume hoặc refresh profile.
4. Khi subscribe event mới của HUD/scene thì tháo listener trong Exit/OnDestroy theo cấu trúc hiện tại. Chỉ sound/VFX ăn được dùng BiteReached; stat/kho đã commit ở drop, tuyệt đối không cộng/trừ lần nữa trong animation event hoặc completion.
5. Khi load/resume Dinner, spawn/bind actor ở Idle; món đã dùng trong save chỉ để cập nhật slot, không replay Eat hoặc consume. End day không cần chờ animation; dừng presentation khi fade/chuyển scene, không để callback trễ phát logic ngày mới. Thuốc giữ logic riêng, chưa yêu cầu animation uống thuốc.
6. Nếu cần giữ cả hai variant và level upgrade, dùng API bind ở trên; không tạo6bản copy vợ với data/stat riêng. Phần bản sao chỉ render: scripts gameplay/Animator/physics trong visual copy bị tắt trước activation; stat wife nằm ở profile hiện tại như cũ.

## Kiểm tra khi tích hợp

- New game và resume: đúng hai actor, đúng mặt, giữ scale/anchor camera; vợ thử Lv0 và Lv2/Lv5.
- Kéo food vào đúng người chỉ chạy1Eat, một lần dùng đồ/stat; kéo sai/thả ngoài không chạy. Refresh/save/reload không lặp transaction/animation.
- Tay chỉ là nắm tròn, không có cánh tay render. Miệng chỉ vài nét anime và bốn frame, không trở về môi tô khối trong Idle. Không bật Speaking Lip gốc chồng lên miệng Spine.
- Đổi cấp ngoại hình không mất tóc/áo, không tạo actor đôi, miệng/tay vẫn căn đúng; không sửa prefab gốc hoặc shop visual.
- End day trong lúc đang ăn, thoát/resume và modal shop: không callback cũ ảnh hưởng stat/save; flow ngày và các luật tiền/Hunger/Health hiện tại giữ nguyên.
- Chụp/native Play Mode ở360/540/720. Các kiểm tra asset/presentation độc lập có ở `Preview/Validation.txt` và `Preview/PlayModeValidation.txt`; chúng không thay thế test production flow của bạn.

Không có file DiningRoom/AGENTS/profile/Dinner runtime hiện hữu nào được sửa trong lượt làm asset Spine này. Các file mới chỉ nằm trong Assets/Prefabs/DinnerSpine, Assets/Art/Characters/DinnerSpine, Assets/Presentation/DinnerSpine và Design/Characters/DinnerSpine.

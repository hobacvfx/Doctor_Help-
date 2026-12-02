# Triển khai Mini Generator minigame

Bạn đang làm trong Unity project `F:\Doctor_Help!\Doctor_Help\Doctor_Help`, Unity 6000.3.9f1. **Nhiệm vụ này là triển khai tính năng bằng code và nối scene/prefab**, dùng bộ art đã chuẩn bị. Các dòng “chưa code” trong phần thiết kế AGENTS.md mô tả trạng thái trước handoff, không cấm triển khai theo yêu cầu này. Đọc AGENTS.md hiện tại và code mới nhất trước khi sửa; không ghi đè công việc không liên quan của người dùng/agent khác.

## Đọc trước và dùng đúng asset

- `AGENTS.md`, mục “Minigame Mini Generator”.
- `Design/Minigames/MiniGenerator/Production/README.md`.
- `Production/ArtLayout.json`: camera tham khảo, vị trí, kích thước đầy của thanh, đường dẫn renderer/anchor và GUID sprite.
- `Production/AssetManifest.json`: 11 PNG mới và prefab art, hash/GUID, kiểm tra căn trạng thái nút.
- `Production/ReuseUIReferences.json`: asset UI hiện có phải tham chiếu lại, có cả field/fileID của UI đang nằm bên trong Dart.
- `Production/GameplayDefaults.json`: thông số đã chốt.
- Ảnh `Production/Phone_ReadyArt.png`, `Phone_PressedArt.png`, `Tablet_ReadyArt.png`, `TallPhone_IdleArt.png`: bố cục/art tham khảo đã render từ asset tách thật. Đây là ảnh tĩnh, không phải minigame đã chạy.

Asset production duy nhất cần dùng cho màn chơi:

- `Assets/Prefabs/Minigames/MiniGeneratorConsole_Art.prefab` (GUID `537018fdb100e9e43bb14cc2cc071818`): nested art gốc cho world minigame; không có UI hoặc gameplay MonoBehaviour.
- PNG tách lớp tại `Assets/Art/Minigames/MiniGenerator/`.
- Máy nhỏ để đặt trong phòng tầng hầm là asset có sẵn `Assets/Art/Props/MiniGenerator/MiniGenerator_Side.prefab`; không nhầm với prefab console fullscreen ở trên, không duplicate máy nhỏ/art này.

**Không dùng các PNG concept nguyên màn hình làm background production**, vì chúng có cả thanh/số/nút minh họa bake sẵn. Không lấy các bản nền/gauge sai ở revision cũ. Không vẽ lại art. Nút đỏ Normal đã được sửa theo yêu cầu cuối: **nắp phải lồi hẳn lên như nút xanh**, không được dùng bản đỏ cũ trông bị kẹt.

## Kết quả cần có

Trong tầng hầm Player_Home, máy mini có nút **Use** phía trên, cùng kiểu các nút shop/upgrade hiện có. Kiểm tra scene trước: nếu người dùng đã đặt máy thì dùng instance đó, không sinh thêm; nếu chưa có, đặt đúng một instance prefab máy nhỏ ở vị trí hợp lý trong tầng hầm và kiểm tra render, không xê dịch bố cục/nội thất cũ. Không thay máy phát lớn hoặc logic nâng cấp/đứt dây/sản lượng điện thụ động của nó.

Bấm Use mở minigame fullscreen theo cách trình bày của Dart: camera/world riêng, nền cover, Headbar bình thường, nút đóng trong Safe Area. Có hai thanh điện/thời gian và hai nút cơ khí tròn ở dưới. Đóng thì trả lại camera/input/Canvas trạng thái trước đó. Giữ FPS overlay theo AGENTS; đừng tắt canvas chứa FpsOverlay.

Chuẩn bị wrapper prefab và instance UI/camera cần thiết trong scene trước Play, đóng mặc định; không đưa UI xuống DontDestroyOnLoad. Tái sử dụng nested art prefab, không chép toàn bộ hình học thành bản rời mất liên kết.

## UI dùng chung — yêu cầu bắt buộc

**Không copy PNG/font/UI có sẵn sang folder MiniGenerator; không tạo Headbar_MiniGenerator, button skin mới, popup thưởng riêng cùng một bản vẽ.**

- Headbar: nested instance `Assets/Resources/UI/Headbar.prefab`, nguyên icon, font, layout và Settings đang có.
- Use/action: `PopupActionButton.prefab`/Button_Confirm hiện có; với world button tham khảo `Assets/Prefabs/Desk/HomeShopButton.prefab`/nút shop-upgrade đang dùng. Chữ là Text riêng; PopupActionButton là frame, không mặc định rằng nó có sẵn Text.
- Exit: button/skin hiện có từ Dart hoặc shared close visual tương ứng, không vẽ chữ EXIT hoặc một khung mới vào ảnh.
- Thưởng: cùng UI và cấu trúc popup nhận thưởng Dart, nút Claim có sẵn, icon điện có sẵn và số thưởng là Text động. Không dùng `Reward_Electricity_100.png` để hiện thưởng biến thiên vì số 100 đã bake trong ảnh.
- Font: `Assets/Art/UI/Newspaper/Fonts/OldStandardTT-Bold.ttf`, theo các popup hiện tại; không thay bằng font lookalike.

Một số UI (Exit/reward popup) hiện là subtree trong `DartMinigame.prefab`, chưa có prefab độc lập. Nếu cần share để đặt sẵn cả hai minigame, hãy **tách đúng một shared prefab từ UI hiện tại và cho cả Dart lẫn Mini Generator dùng chung nested instance**, giữ hình ảnh/layout và reconnect các field `exitButton`, `rewardPopup`, `rewardCard`, `rewardText`, `rewardConfirm`. Không tạo một bản copy UI chỉ dành cho Mini Generator, không làm hỏng Dart. Nếu đã có shared prefab mới trong code hiện tại thì dùng luôn. Thực hiện bằng Unity prefab API để giữ GUID/refs và kiểm tra lại Dart sau refactor.

Cụm vỏ đồng hồ, hai nút tròn là **vật thể được vẽ**, không phải khung UI; dùng các SpriteRenderer trong art prefab. Không thay vỏ đồng hồ bằng PaperSlot/clipboard, không đổi hai nút vật lý sang skin PopupActionButton.

Màn chơi **không có tiêu đề MINI GENERATOR, không có +1/+2 trên màn, không có câu hướng dẫn màu trắng ở đáy**. Tutorial sẽ làm sau, không triển khai tutorial hoặc hint mới trong task này. Nhãn Power/Time, số Power/Time và popup thưởng vẫn hiện bình thường bằng Text riêng, không bake vào PNG.

## Luật lượt chơi

Các mặc định expose/config được, ít nhất decay interval không hardcode:

- Power min 0, max 100.
- Một lượt 5 giây.
- Tap đầu +1; đổi sang nút còn lại so với tap hợp lệ trước trong cùng lượt +2; tap cùng nút +1.
- Từ tap đầu, hao 1 Power mỗi 0,4 giây. Tap không reset lịch hao; không hao khi Idle/Reward. Không âm.
- Không có chi phí, quảng cáo hoặc hạn số lượt/ngày được yêu cầu; không sao chép giới hạn 3 phi tiêu của Dart.

Flow `Idle → Running → Reward → Idle`, có đường đóng/hủy:

1. Mở popup: Power=0, Time đầy/5.0s, chưa chạy. Không tính thao tác bấm Use là một tap minigame.
2. Lần nhấn hợp lệ đầu tiên cộng 1, ghi nút đầu, bắt đầu đồng hồ 5 giây và lịch hao từ thời điểm đó.
3. Tính một tap trên **pointer down**, không chờ click/up và không tự lặp khi giữ. Chuỗi L,L,R,L cộng 1,1,2,2 trước hao. Pointer down lặp khi ngón đó vẫn giữ không được tính thêm.
4. Hai nút hỗ trợ touch/chuột; thao tác đổi nút được xét theo thứ tự nhấn thực tế. Reset lịch sử luân phiên mỗi lượt. Tới 100 thì clamp nhưng vẫn ghi nút vừa nhấn.
5. Dùng thời gian chính xác, không phụ thuộc FPS. Trước xử lý tap, cập nhật các tick hao đã tới hạn và kiểm tra deadline. Nếu tap đến tại/sau deadline, chốt lượt trước, hiện Reward và **bỏ tap đó**, không tính vào lượt mới. Với 5s và 0.4s, có 12 tick hao ở 0.4…4.8 giây.
6. Hết 5s: freeze số Power còn lại sau hao, cộng đúng số này vào điện profile **một lần**, tự mở popup thưởng. Power còn lại 0 vẫn phải kết thúc lượt/hiện kết quả; đừng gọi API cộng giá trị âm.
7. Reward modal khóa cả hai nút; không cho tap xuyên/giữ từ lượt cũ sang lượt mới. Claim/đóng popup thưởng chỉ trình bày nhận thưởng, không cộng điện lần hai. Sau khi modal thực sự đóng, reset Power=0, Time đầy và chờ **một lần nhấn mới** để bắt đầu lượt sau.
8. Exit khi đang Running: hủy toàn bộ lượt chưa chốt, không thưởng phần đang có. Không xóa điện đã nhận ở lượt trước. Mở lại bắt đầu Idle, không khôi phục đồng hồ dở.

Released/Pressed: ngoài lúc nhấn cả hai phải dùng sprite Released lồi lên. Khi pointer down đổi đúng nút sang Pressed; pointer up ở ngoài, cancel, mất focus, mở Reward hoặc đóng game đều trả về Released. Không animate cả vòng đế/scale cả nút; 4 PNG đã có cùng pivot/kích thước và vòng đế cố định.

## Dùng art prefab đúng cách

- Background: `Background`, Sprite 1152×1536, PPU160 → world 7.2×9.6. Scale cover cho camera, không kéo méo; giữ phần chơi giữa màn hình. Tham khảo base ortho 4.8, minimum visible width 5.4 và kiểm tra phone dài/iPad.
- `Gauge/Frame` là sprite vỏ có hai cửa sổ alpha thật, nhãn/số để trống.
- `Gauge/Power/Well`, `Gauge/Time/Well` là backing tối; `.../Fill` là lớp fill có pivot BottomCenter, SpriteRenderer Tiled, luôn neo đáy. **Giữ texture hatching không bị kéo dãn theo mức đầy**: thay `SpriteRenderer.size.y`/clip, không scale toàn bộ sprite/khung. Lấy chiều cao đầy từ `ArtLayout.json` hoặc Well.size; Fill ở Idle có thể đang disabled/height 0.001, đừng dùng giá trị đó làm max height.
- Vỏ opaque hiện đã che phần chữ nhật ngoài cửa sổ. Hai mask PNG/native SpriteMask tùy chọn có sẵn ở `Gauge/Optional Window Mask`; đang disabled. Nếu dùng mask thì bật đúng mask, gán maskInteraction cho đúng renderer và giữ sorting range riêng Power 10–19 / Time 20–29. Frame order 50 và buttons 60, không để hai mask ảnh hưởng lẫn nhau.
- Empty transforms tại `Gauge/Anchors/{Power_Label,Time_Label,Power_Value,Time_Value}` là mốc để đặt Text thật. Bind reference trực tiếp; project world point lên Canvas đúng camera. Có thể chỉnh readout/font/layout trong wrapper prefab, tránh viết các hằng số bố cục vào Update.
- Hai renderer: `Buttons/Left/Art` và `Buttons/Right/Art`; CircleCollider2D ở parent. Copper=trái/đỏ-đồng, Teal=phải/xanh. Sprite Released/Pressed và GUID ở ArtLayout/AssetManifest. Không nhân scale lần nữa hoặc thay pivot.
- Không thay art production bằng ảnh nguyên màn `ApprovedOriginal_Console_Base.png` hoặc các ảnh preview; các ảnh đó chỉ để đối chiếu.

## Profile, thưởng và vòng đời

Đọc `PlayerProfileService.AddElectricity(int)` và phần `DartMinigame` xử lý `shownReward`, `Headbar.Hold`, `CloseReward`, `FlyReward` trước khi làm. Không tự ghi save từ UI, không thay schema profile chỉ để lưu một lượt 5s. Mỗi tap chỉ đổi round state trong RAM. Lượt kết thúc mới gọi `AddElectricity(amount)` đúng một lần, tuân thủ autosave/flush ngoài ngày làm việc hiện có. Claim chỉ puff/icon điện bay về Headbar theo API chung; số đã commit không cộng lại. Theo Dart, Headbar giữ số cũ chờ Claim rồi chạy `FlyReward(..., alreadyHeld: true)`; không giữ/nhả lượng thưởng hai lần. `+0` không cần icon flight.

Tách logic lượt thuần khỏi input/presentation/profile để test được. Chặn mở popup, kết lượt hoặc Claim trùng. Hủy tác vụ/listener khi đóng/hủy; restore chính xác camera masks, Canvas/input, Settings và Sprite trạng thái. Không để tick/award callback của lượt cũ chạm lượt mới. Pause/mất focus theo luật game hiện có: không cộng dồn thời gian chạy nền; trả trạng thái nút về thả. Không dùng save thật hoặc PlayerPrefs completion thật để test.

**Đặc biệt kiểm tra world input:** physical buttons phải nhận tap đúng camera minigame. Không dùng một `IsPointerOverGameObject()` toàn cục làm mọi tap bị chặn bởi chính modal/backdrop fullscreen. Phân biệt nền minigame với Headbar/Exit/Settings/Reward đang chặn input, đồng thời khóa tương tác Player_Home bên dưới. Bấm UI không được đồng thời phát điện hoặc kích hoạt cửa/nội thất.

Không thay Dinner/day checkpoint, production của generator lớn, giá shop hoặc các cơ chế khác. Không thêm tutorial, daily cap hoặc quảng cáo mới.

## Kiểm chứng và bàn giao

- Logic deterministic: idle không tự chạy; first tap +1; alternate +2/repeat +1; decay từng 0.4s không reset bởi tap; clamp 0/100; 12 tick/5s; dồn nhiều frame vẫn đúng; deadline tap bị bỏ; repeat round không cộng lại thưởng.
- Giao dịch/lifecycle: Exit trước timeout không thưởng, End 5s thưởng một lần, double Claim không cộng lại, Reward chặn tap, Claim xong chỉ tap mới khởi động; pause/focus/cancel/close trả hai nút về thả và không có callback cũ.
- Play Mode qua Use thật → tap bằng input/raycast thật → hết lượt → Claim/icon flight → chơi lại → Exit/restore Home. Test cả hai nút, nhả ngoài và hai ngón; không chỉ gọi trực tiếp callback để kết luận input hoạt động.
- Kiểm tra 540×960, phone dài 540×1170, iPad 768×1024; không crop nút/thanh, Headbar/Exit an toàn, đúng font/skin, không hiện tiêu đề/hint/+1/+2. Regression Dart nếu có tách shared UI, và camera/Home input sau thoát.
- Dùng preview/save riêng; giữ ASTC mobile, không mipmaps. Giữ prefab nested/shared refs. Chụp ảnh và ghi rõ Edit Mode/Play Mode/Android nào thực sự đã kiểm tra; không gọi compile/reference khác null là đã test gameplay.
- Cuối cùng cập nhật đúng mục AGENTS.md từ “asset sẵn, chưa triển khai” sang trạng thái thực tế, liệt kê file chính, test đã chạy và phần chưa kiểm tra. Không viết lại toàn bộ AGENTS.md hoặc tạo file Agent khác.

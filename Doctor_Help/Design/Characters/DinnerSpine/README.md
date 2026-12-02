# Dinner Spine actors — 2026-12-01

Runtime đã tích hợp vào DiningRoom: End day chạy Eat → Chew trong 3 giây cho người có thức ăn, rồi fade/lời dẫn. `DinnerSpineActor` tắt cả PlayerHomeMovement và PlayerHomeCharacterAnimation kế thừa để chỉ DinnerIdle điều khiển All. Xem kiểm chứng mới tại `Design/DinnerRuntime/Ending/Validation.txt`.

Hai prefab variant mới, không sửa prefab nhân vật gốc:

- `Assets/Prefabs/DinnerSpine/Player_avatar_Dinner.prefab` kế thừa `Assets/2D_Assets/Player_avatar.prefab`.
- `Assets/Prefabs/DinnerSpine/Receptionist_Dinner.prefab` kế thừa `Assets/2D_Assets/Staff/PlayerReceptionist/Receptionist_Lv0.prefab`.

Spine điều khiển hai bàn tay, miệng và driver jaw_motion cho hàm dưới. Thân, đầu, mắt, tóc và trang phục giữ sprite/rig Unity hiện có để không làm mất ngoại hình hoặc các cấp lễ tân. Khi nghỉ dùng miệng gốc và ẩn toàn bộ tay/miệng Spine; chỉ Eat/Chew mới chuyển sang miệng hoạt hình và tay.

## Art và chuyển động đã sửa theo yêu cầu mới nhất

- Tay dạng nắm tròn hoạt hình, không ngón tách rời/khớp/ngón tay thật; tay cầm thìa có một ngón cái nhỏ. Tay còn lại là nắm tròn.
- Chỉ có bàn tay được render. Bone `upper_arm → forearm → hand` và chuỗi tay còn lại vẫn tồn tại để tạo quỹ đạo vai–khuỷu–cổ tay; không có attachment cánh tay/bắp tay nên không cần tắt ảnh cánh tay.
- Miệng anime tối giản. **Chew luôn khép miệng**, bốn pose kín cùng chuyển động cằm/hàm rất nhẹ; attachment Mouth2 mở chỉ dùng lúc nhận thìa trong Eat, không có trong Chew. Không môi tô khối, răng chi tiết hoặc nét giải phẫu.
- `Idle` Spine: ẩn cả ba slot, không hiện tay/miệng mới. Nhân vật chạy Idle Unity gốc qua bản copy DinnerIdle đã chuẩn hóa vị trí; hiển thị miệng gốc.
- `Eat`: 2,5 giây, một lần: lấy đà → xúc theo cung nhỏ → nâng thìa theo Bézier cong, chậm–nhanh–chậm → vượt nhẹ/ổn định ở miệng → giữ nhịp → hạ theo cung khác → settle. Cổ tay xoay theo nhịp riêng. Event `bite` tại1,25giây.
- `Chew`: 0,8giây/lượt, bốn pose miệng khép; jaw_motion co giãn phần hàm dưới nhẹ theo nhịp. Điểm đầu/cuối cùng pose trung tính. Controller chạy3lượt sau Eat rồi về Idle; PlayChewLoop cho phép lặp riêng.

Mỗi actor có3slot Spine render (miệng, hai tay),9bone và hai chuỗi bone tay ẩn; atlas512×256, straight alpha+sRGB, không mipmaps, Android/iOS ASTC4×4 để giữ nét miệng nhỏ. Chỉ animation presentation, không inventory/stat/save/flow.

## File chỉnh Spine

- `PlayerDinner/PlayerDinner.spine` và `ReceptionistDinner/ReceptionistDinner.spine`: project **Spine Essential4.3.26** chỉnh được.
- `.source.json` cùng thư mục: nguồn bone/key/attachment; `images/`: sáu PNG hiện dùng (tay, miệng). Region scale được author rõ để Spine import không phóng ảnh về kích thước pixel gốc.
- `Parts/`: hai tay và bốn frame miệng; hai má đã bỏ và chuyển vào Revision2/ArchivedParts để giữ lịch sử; `SourceArt/`: sheet cuối đã chọn. Không dùng các bản tay giải phẫu hoặc môi tô khối trước yêu cầu sửa.
- `ArtPrompts.md`: prompt tay/miệng, tạo bằng built-in image_gen; má phồng bổ sung có prompt ở Revision2/ArtPrompt.md và Revision2/FlatCheekPrompt.md.
- `PackSettings.json`: packing straight alpha. Export JSON bằng Spine CLI, pack riêng với settings này; export default json+pack dùng PMA nên không được trộn tùy ý với material straight alpha.
- Runtime JSON/atlas/material/SkeletonData: `Assets/Art/Characters/DinnerSpine/`.
- Controller độc lập: `Assets/Presentation/DinnerSpine/DinnerSpineActor.cs`, namespace `DoctorHelp.DinnerSpinePresentation`.

Quy trình CLI import/export theo [Spine CLI](https://en.esotericsoftware.com/spine-command-line-interface). Giữ Editor/Runtime cùng nhánh4.3 và giấy phép Essential; không dùng weighted mesh/IK constraint yêu cầu Professional.

## Revision4 — bám Idle, miệng vợ và chuyển hiển thị

Đây là bản hiện tại. Dinner Spine là child của **All đang hoạt động**, kể cả sau khi bind ngoại hình vợ nâng cấp. Rig, miệng và phần hàm cùng đi theo độ nghiêng/nhún của All; Idle Unity vẫn chạy trong Eat/Chew. Controller giữ original mouth renderer đúng trạng thái: Idle hiện miệng/đầu gốc, ẩn mesh và toàn bộ slot Spine; ăn/nhai thì ngược lại; kết thúc/hủy trả về bản gốc.

Bản copy `Assets/Art/Characters/DinnerSpine/Idle/DinnerIdle.anim` giữ chuyển động Idle cũ nhưng trừ vị trí gốc x0,75 và chuẩn hóa scale đầu clip, để không làm lệch bố cục phòng. OverrideController chỉ dùng trong hai variant Dinner; không chỉnh NPC_Idle.anim/All.controller dùng chung. Không tắt Idle để che lỗi đồng bộ.

Miệng vợ khi ăn: hạ0,08world units, thu nhỏ10%; đầu thìa được cập nhật theo vị trí mới. Miệng gốc lúc nghỉ giữ nguyên. Trong project Spine, Idle cũng key attachment=null cho cả miệng và hai tay; Eat/Chew key lại đủ ba slot.

Native validation và GIF mới ở Revision4/. Kiểm tra All nghiêng3,15độ, sai lệch XY từ rig đến mốc miệng gốc bằng0, đổi hiển thị mỗi frame, đủ lượt Eat/Chew/Idle và bind Lv2 trong Play Mode. Không thay scene hoặc giao dịch/profile Dinner.

## (Lịch sử) Revision3 — bỏ má, thêm cằm/hàm co giãn nhẹ

Đây là bản hiện tại: bỏ hoàn toàn bone/slot/attachment/region atlas của hai cục má. Giữ nhai khép miệng và quỹ đạo thìa đã sửa. Bone jaw_motion trong Spine điều khiển co giãn dọc phần35%phía dưới đầu, khoảng0,9524–1,0476 lần; tương đương khoảng±1,7%chiều cao cả đầu. Mắt/mũi/miệng và tóc không bị scale.

Controller DinnerSpineActor dùng hai Sprite asset tham chiếu đúng texture đầu gốc (Assets/Art/Characters/DinnerSpine/HeadSlices), chia phần trên cố định và phần hàm dưới neo mép trên. Không vẽ lại đầu và không cần weighted mesh/Spine Professional. Bind ngoại hình vợ dựng lại phần hàm theo đầu đúng level. API TryPlayEat/BindReceptionistAppearance và các GUID cũ giữ nguyên.

Preview và validation hiện tại: Revision3/. Native kiểm tra mắt đứng yên, nhai khép miệng, jaw về trung tính khi Idle, rebind Lv2 và Play Mode không lỗi/không dùng save thật.

## (Lịch sử) Animation revision2 — sửa nhai và giật thìa

Nguồn giật xác định được: góc vai/cổ tay cũ wrap353–356° giữa0,433–0,467giây. Đã unwrap góc liên tục, giữ một nhánh khuỷu, nới phạm vi bone ẩn để tránh sát giới hạn với tay ở đĩa, bake60Hz. Không có IK constraint runtime. Quỹ đạo nâng cong lệch tối đa khoảng48px khỏi dây cung thẳng; tốc độ dùng easing theo từng pha, có anticipation, overshoot nhỏ, wrist follow-through và settle. Native kiểm tra240Hz ghi max bước cổ tay khoảng4,2px nguồn thay vì cú xoay gần360°.

Preview mới tại `Revision2/`, gồm NativeValidation.txt, PlayModeValidation.txt và GIF render Unity. `Revision2/Before/` giữ bản trước. Các API/controller/prefab GUID không đổi; chỉ dữ liệu animation, atlas và source art của hai actor được cập nhật. Không sửa code gameplay/scene đang do Claude quản lý.

## Dùng trong game

Xem `CLAUDE_INTEGRATION.md`. Không tự nối vào scene/controller đang do Claude sửa để tránh ghi đè công việc song song. Prefab gốc, shop/catalog, scene DiningRoom, AGENTS.md, profile và các script Dinner hiện có không bị chỉnh trong lượt này.

`DinnerSpineActor.TryPlayEat()` chỉ gọi sau giao dịch dùng thức ăn thành công. `BiteReached` và `EatingFinished` chỉ phục vụ âm thanh/VFX; không trừ kho, cộng stat hoặc phát End day từ các event này. Đang ăn thì từ chối yêu cầu ăn chồng; có thể gọi PlayIdle để hủy presentation.

Vợ: gọi `BindReceptionistAppearance(equippedVisualPrefab)` với visual lễ tân hiện được equip. Nó giữ đúng hai prefab variant bằng cách thay bản sao ngoại hình trong variant vợ, không đổi stat/profile, không instantiate card shop. Có kiểm tra Lv2 trong project thử. Miệng anime và Spine tay vẫn giữ, vị trí miệng được căn lại theo visual mới. Không truyền chính variant Dinner vào hàm bind này.

## Kiểm chứng

Revision4/ chứa preview và validation hiện tại; Revision3/ là lịch sử; Revision2/ là lịch sử; Preview/ giữ lịch sử bản đầu cùng GIF alias đã cập nhật. Các khung render và GIF từ Unity thực, không phải ảnh AI giả animation. Validation.txt kiểm tra prefab variant thật, không missing script, event/chống ăn trùng, Eat→Chew→Idle, bind ngoại hình Lv2 và render trong bản sao căn phòng. PlayModeValidation.txt kiểm tra automatic Spine updates trong Play Mode riêng, với source gameplay bị tắt trên instance thử và không dùng save thật. Chưa nối vào flow Dinner production hoặc kiểm tra Android thật; Claude phụ trách phần nối theo hướng dẫn.

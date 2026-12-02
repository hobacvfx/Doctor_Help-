# Task cho Claude Code: triển khai Dinner và ranh giới kết ngày mới

Làm việc tại `F:\Doctor_Help!\Doctor_Help\Doctor_Help` (Unity 6000.3.9f1, Android portrait). Người dùng đã duyệt art/UI, yêu cầu bạn code đầy đủ tính năng sau. Không dừng ở plan. Đọc AGENTS.md và Design/Art/STYLE_GUIDE.md trước; giữ nguyên chỉnh sửa không liên quan. Không dùng save thật để thử nghiệm.

## 1. Nguồn chuẩn và phạm vi

- Luật mới trong prompt này và mục bữa tối của AGENTS.md thay thế luật cũ trừ stat ở đầu Dinner, checkpoint/tăng ngày trước cutscene và quảng cáo ngay sau report.
- Chỉ triển khai gameplay, dữ liệu/profile, save/resume, flow, spawn và binding UI. Art đã xong; không vẽ lại, không đổi bố cục phòng/người dùng đã đặt, không thay asset bằng placeholder.
- Scene production: `Assets/Scenes/DiningRoom.unity`. Bản nhìn mẫu đã duyệt: `Assets/Scenes/DiningRoom_DesignDemo.unity`. Chuyển/ghép UI từ prefab vào production scene qua Unity API, giữ camera, room prefab, pivot và các mốc do người dùng bố trí. Không đổi tên scene thành DinningRoom/DiningRoom_Cutscene. Build Settings đã được sửa về DiningRoom; kiểm tra lại đường dẫn thực tế.
- Bản chuẩn hiện tại: `Design/DinnerDesignDemo/Dinner_Default.png`, `Dinner_FoodPlaced_Preview.png`; bản art thịt sóc mới ở `Design/DinnerDesignDemo/SquirrelGentle/`. Các thư mục Revision2/Revision3 và tài liệu cũ là lịch sử, không dùng thời điểm decay trong đó.
- Asset/GUID/dimensions nằm trong `Design/DinnerImplementationHandoff/AssetManifest.json`. File `UnityDependencies.txt` là danh sách phụ thuộc của asset, không phải danh sách các file cần sửa.

## 2. Flow và thời điểm kết ngày — yêu cầu quan trọng nhất

Flow mục tiêu: Preparation → phiên khám hiện tại → hết bệnh nhân cuối → cutscene win/fail nếu có theo luật cũ → report → Continue → DiningRoom tương tác của **cùng ngày N** → nút End day → chốt ngày N → đầu ngày N+1 → Preparation.

**Chỉ bấm End day trong Dinner mới chính thức hết ngày.** Không tăng ngày, chạy daily reset, trừ Hunger/Health, quyết toán hay gọi quảng cáo kết ngày ở thời điểm rời Office, hiện cutscene, đóng report hoặc vào Dinner.

1. Cuối phiên khám, đối chiếu đúng/sai và tạo snapshot kết quả chỉ để trình bày cutscene/report. Freeze dữ liệu của phiên khám, số bệnh nhân, thu nhập thụ động/vàng theo phút và thời gian khám tại đây; thời gian ăn tối/đứng xem báo không được làm thay đổi kết quả phiên khám.
2. Report vẫn có danh sách/kết quả, TOTAL EARN/LOSS như hiện tại. Tuy nhiên report là trình bày snapshot, chưa sửa ledger profile. Nếu animation số dư/Headbar báo đang giả định đã CompleteDay, tách nó thành preview; không hiển thị preview như tiền đã có thể tiêu trong Dinner. Phân biệt số dư dự kiến sau quyết toán với số vàng thật đang dùng để mua đồ.
3. Audit toàn bộ event/hook cũ cuối ngày, dời sang sau End day. Bao gồm các việc hiện thấy trong CompleteDay và các call site liên quan: cộng/trừ NetGold/thưởng/phạt, rating/dayRatings, Walter quest RecordEarnings/CloseDay và objectives, difficulty/streak, ghost/death counters, street rock progression, dirt theo bệnh nhân, điện tiêu thụ/máy phát, expiry/reset theo ngày (kể cả Dart), currentDay/playSeconds, và quảng cáo kết ngày. Đây là danh sách tối thiểu; tìm các logic khác dựa currentDay/checkpoint/end-of-day để không bỏ sót. Không dời hậu quả tức thời hợp lệ trong phiên khám như tiền Give sang cuối ngày.
4. Điện/máy phát: lấy quyết định một lần ở ranh giới End day mới, không ClaimDayProduction lúc bệnh nhân cuối rời Office. Giữ công thức và hành vi retry hiện có. Không tự đổi cơ chế máy phát/điện khác.
5. Khi End day: khóa chống double-click, tạo candidate từ **profile hiện tại sau mua/dùng đồ Dinner**, áp dụng pending settlement cho ngày N một lần, rồi tăng N+1, thực hiện khởi tạo stat/ngày mới, reset lượt ăn, xóa trạng thái Dinner/pending kết quả tương ứng; lưu checkpoint nguyên tử trước khi vào Preparation. Không dùng `result.GoldAfter` cũ để ghi đè vàng sau giao dịch Dinner: cộng NetGold đã cache vào số dư thực hiện tại đúng một lần.
6. Quảng cáo cuối ngày chuyển ra sau End day và sau checkpoint thành công, giữ service/policy hiện có; không chạy quảng cáo ở Continue report hay resume Dinner. Ad lỗi/không có thì tiếp tục, không rollback ngày. Giữ chặn placement trùng.
7. Ngày không có bệnh nhân/khách đều rời không được khám vẫn phải đi qua report → Dinner → End day; giữ điều kiện có/không cutscene hiện tại.

Tách rõ tính kết quả để trình bày và commit kết ngày. `DayCompletionService.Complete()` hiện vừa evaluate vừa CompleteDay nên không được gọi nguyên trạng trước cutscene nữa. Không giấu Dinner bên trong state cũ chỉ để né ràng buộc DayFlowPlan.

## 3. Hunger/Health và consumable

- Player và wife có Hunger/Health riêng, float 0..10, khởi tạo 7/7. Stat ẩn, không số hoặc progress bar.
- **Đã chốt với người dùng: cả Hunger và Health chỉ giảm vào đầu ngày hôm sau, sau End day.** Không giảm khi vào Dinner, mở UI, load/resume, hiện report hoặc spawn.
- Hunger giảm `1.25 + elapsedDays * 0.05`; Health giảm `1 + elapsedDays * 0.05`. Quy ước rõ cho implementation: elapsedDays là số ngày lịch đã hoàn tất trước ngày mới; ngày 1→2 dùng 1 (Hunger -1.30, Health -1.05), ngày 2→3 dùng 2. Tài khoản mới ngày 1 bắt đầu 7/7, không trừ hồi tố. Giữ float, không round stat thành số nguyên.
- Đồ ăn/thuốc tăng stat ngay tại bữa tối, clamp 10; đầu ngày mới mới decay. Không tự cộng phần vượt max vào ngày sau.
- Data gốc đầy đủ: `Assets/Data/Dinner/DinnerDesignCatalog.json` (`designOnly: true`, chưa phải runtime profile). Tạo catalog/profile chỉnh được trong Inspector với ID ổn định, không lấy tên hoặc thứ tự làm khóa; không ghi đè Inspector khi khởi động. Chuyển chính xác data hiện có.
- Chín món: PoorBread +1; Potato +0.75; Cake +2; PremiumBread +1.5; Spaghetti +1.75; FruitPlate +2.25; Soup +1.25; Turkey +2.5; Squirrel +0.5 Hunger.
- Ba thuốc gia đình: Antibiotic +3, Ginseng +2, Supplements +1 Health. Tách ID/kho Dinner khỏi thuốc khám Office; không làm thay công thức bệnh.
- Tất cả giá ban đầu 10 gold, chỉnh được. Description thức ăn cố ý ghi `Reduces Hunger by ...` dù phép tính nội bộ là tăng Hunger; không sửa ngược câu này. Thuốc ghi Restores Health.
- New game có đúng 1 Squirrel và 1 Potato, các item còn lại 0. Seed một lần khi tạo dữ liệu mới, không tặng lại mỗi lần load scene/app/ngày. Save cũ cần migration tường minh cho trường mới, stat thiếu mặc định 7; tránh JsonUtility thiếu trường float thành 0 hoặc tự reset dữ liệu đã có. Không hồi tố decay cho các ngày trước khi feature tồn tại. Ghi rõ policy khởi tạo kho cho save cũ trong báo cáo.
- Mỗi người tối đa một suất ăn mỗi ngày, cả ngày đúng hai slot ăn. Drag giống cho thuốc Office; nhận sai loại/thả ngoài/slot đã ăn/hết hàng/cancel không trừ đồ hay tăng stat. Hành động được chấp nhận trừ 1 item và cộng stat/cờ đã ăn trong cùng giao dịch; không trừ hai lần do event kéo lặp.
- Được End day mà không cho ai ăn hoặc chỉ một người ăn.
- Thuốc có slot riêng trên người từng nhân vật khi Health<8, ẩn ngay khi >=8. Chỉ nhận medicine; không dùng food slot/ăn mất lượt. Chưa có yêu cầu giới hạn liều/ngày, không tự thêm. Chặn đồng thời một giao dịch đang xử lý. Không thêm chết/game over hoặc hình phạt mới khi stat=0.
- Shop đủ cả 12 món, mua cần đủ vàng, trừ vàng và cộng đúng item; tồn kho không âm. Shop Dinner dùng được ngay bữa tối ngày 1, không kế thừa gate `ShopsOpen` ngày 2 của shop nội thất một cách vô tình.

Ví dụ kiểm chứng: Dinner ngày 1 player Hunger7 ăn Squirrel→7.5; wife7 ăn Potato→7.75. End day→ngày2 dùng elapsedDays1, hai Hunger lần lượt6.20 và6.45. Health7 không dùng thuốc→5.95. Nếu dùng Antibiotic khi Health7→10, đầu ngày2 còn8.95.

## 4. Lưu/resume và idempotency

- Trong phiên khám vẫn giữ luật Open checkpoint/RAM: thoát trước checkpoint Dinner thì quay về trạng thái lúc Open, không khôi phục từng bệnh nhân. Không phá luật save chung của các scene ngoài giờ khám.
- Trước khi cho tương tác Dinner, lưu snapshot phiên khám + profile làm việc + ngày N + trạng thái Dinner/pending settlement nguyên tử; vẫn ngày N, chưa phát các event cuối ngày. Đây là checkpoint resume, **không phải CompleteDay**. Save lỗi thì báo/làm retry, chưa mở tương tác giả như đã lưu xong.
- Dinner phải lưu kho/gold/stat/slot đã dùng và pending kết quả bền vững; autosave gộp 1 giây, flush pause/focus/quit theo cơ chế hiện có. Không giữ `workingDayOpen` làm mọi thay đổi Dinner bị mất do chặn autosave, cũng không vô tình lưu giữa phiên khám.
- Relaunch/Editor Play Mode khi có Dinner đã lưu phải vào đúng Dinner đó, bỏ đường buộc Home/Preparation/onboarding không liên quan. Actor/UI bind lại từ profile; không thêm đồ, reset lượt ăn, decay, xét kết quả lần nữa hoặc phát event kết ngày khi resume.
- Pending result cần dữ liệu serializable đủ để quyết toán sau restart (kết quả, NetGold, rating, earnings, counts, IDs và cờ cần thiết). Không giữ mỗi reference RAM, không serialize GameObject/Task; treatment journal hiện chỉ RAM nên không đủ.
- End day phải atomic và idempotent theo ngày/transition: save lỗi không thay profile live sang N+1, không mất đồ/tiền hoặc apply callback hai lần; retry cùng candidate. Save thành công nhưng scene/ad lỗi chỉ retry chuyển tiếp, không CompleteDay/decay lại. Relaunch sau checkpoint thành công vào Preparation ngày N+1.
- Giữ backup/recovery/schema compatibility, không ghi profile trắng lên save lỗi/newer schema. Copy/validate/migrate tất cả trường mới, reset/new game phải xóa đúng tiến trình Dinner. Không dựa duy nhất cờ MonoBehaviour để chống trùng.

## 5. Spawn, UI và asset đã sẵn

- Spawn `Assets/2D_Assets/Player_avatar.prefab` dưới tham chiếu Player_Pos, quay phải; wife dưới Wife_Pos hướng về chồng. Dùng reference Inspector, không tìm object toàn cục theo tên. Dọn actor mẫu chỉ khi thay đúng instance, không spawn trùng mẫu và runtime.
- Wife lấy ngoại hình lễ tân của người chơi từ equipped receptionist slot/level (fallback Lv0), không lấy ngẫu nhiên NPC receptionist của phòng khám hàng xóm. Kiểm tra `Assets/Resources/ShopItems/Receptionists/`, `Assets/2D_Assets/Staff/PlayerReceptionist/`, `ClinicShopItem.equippedVisual`, profile `ReceptionistLevel`. Đừng spawn card cửa hàng. Giữ stat wife khi nâng ngoại hình; giữ rig/animation/material và vị trí/pivot scene đã duyệt. Demo Lv0 là placeholder, không phải logic chọn cấp đã có.
- Toàn bộ UI chuẩn: `Assets/Resources/UI/Dinner/DinnerInterfaceDemo.prefab`. Root Canvas/Headbar/popup/nút phải có sẵn trong scene trước Play; persistent objects chỉ chứa service/state, không spawn UI trong DontDestroyOnLoad.
- Pantry `DinnerInventoryPopup.prefab`: khung512×320, mỏng như Office, slot88×88 PaperSlot, 2 hàng × 5 cột nhìn thấy; 8 ô trống ở lượt đầu, không icon/số giả. Nhiều món hơn thì cuộn ngang cả hai hàng. Không hiện tên item trong kho. Close phải trên; Buy supply trái và End day phải cùng footer.
- Template dùng bind ô kho: **`DinnerInventorySlot.prefab`** (mới chuẩn bị, 88×88, child Item và Quantity Badge/Quantity mặc định ẩn, không tên). Hiện popup có các ô mẫu trực tiếp; khi binding chuyển chúng sang template/dữ liệu đúng, không thêm một lớp ô chồng lên mẫu. Giữ tối thiểu 10 khung trống và đủ 2 hàng khi inventory ít.
- `DinnerFoodSlot.prefab` / `DinnerMedicineSlot.prefab`: **44×44**, đúng 50% bản trước. Không phóng to lại. ClipboardPanel multiplier12 giữ viền nhỏ; Item preserveAspect, góc X nhỏ. X hiện trong demo là mẫu thị giác: khi thêm handler phải thống nhất mô hình consumable dùng ngay, không cho hoàn lại đồ/tăng stat lặp bằng X. Không tự biến preview thành kho thật.
- `DinnerSupplyShopPopup.prefab`: cửa hàng cuộn dọc; 12 card riêng tại `Assets/Resources/DinnerSupplies/`, giữ tên/hình/description/giá/Buy. Hiện ClinicShopItem ở các card chỉ là data holder mẫu; chưa có gameplay consumable, không gọi nhầm luồng equip/nội thất. Tạo binder/definition thích hợp và giữ prefab chỉnh được.
- Status tại `Assets/Resources/UI/Dinner/Status/`: 8 prefab; ảnh rời `Assets/Art/UI/DinnerStatus/` 96×96. Icon tròn30×30 + chữ trắng18 bên cạnh, không nền kéo dài, không You/Wife, không bar. Đi theo đầu actor và safe area, cập nhật sau dùng thuốc/đồ ăn và sau decay.
- Hunger: <2 Starving; [2,5) Very Hungry; [5,8) Hungry; [8,10] Full. Health: <2 Critical; [2,5) Very Sick; [5,8) Mild Fever; [8,10] Healthy. Khoảng7–<8 thuộc Mild Fever đã chốt.
- Art item PNG riêng ở `Assets/Art/Items/Dinner/`, cạnh dài≤256, dimensions chia4, alpha thật; **Squirrel.png256×64 là art nhẹ nhàng cuối cùng**, không dùng Before.png hoặc ảnh xác sóc cũ. Room cũng đã tách nền/bàn+đĩa+nến/2ghế/tiền cảnh ở `Assets/2D_Assets/House_Prop/DiningRoom/`. Không cần vẽ/cắt lại.
- UI dùng sprite con từ CleanClipboardAtlas, không bake text/slots vào bitmap hoặc tách atlas thành ảnh chụp popup. Giữ nested shared `PopupActionButton`, font OldStandardTT-Bold, Headbar, FPS/Safe Area, import mobile ASTC/no mipmaps. Room custom pivot có thể ngoài rect; không reset để căn ảnh lại.
- `DinnerInventoryFilledPreview`, `DinnerInterfacePlatedPreview`, `DinnerStatusGallery`, và scene DesignDemo chỉ là mẫu. Không seed toàn bộ 12 món/đồ đã đặt trên đĩa từ các preview vào game thật.

## 6. Code hiện tại cần đọc trước khi sửa

- `Assets/Scripts/Gameplay/DailyGameLoop.cs`: composition root, DayFlowPlan, evaluate lambda và profile.PlaySeconds.
- `Assets/Scripts/Gameplay/DayFlow/DayFlowMachine.cs`: enum/state order/plan validation (hiện bắt terminal DayResults), đăng ký/tháo listener, retry/cancellation. Mở rộng plan thành bước Dinner/finalization có ý nghĩa, không dựa thứ tự enum, không để UI gọi thẳng bước kế tiếp.
- `Assets/Scripts/Gameplay/DayFlow/DayFlowStates.cs`: IDayProfile/GameScene, DayCompletionService.Complete, DayResultsState hiện complete trước cutscene và ad sau report; đây là luồng cần tách.
- `Assets/Scripts/Gameplay/DayFlow/UnityDaySceneService.cs`: load scene/cutscene, binding view và comment giả định kết quả đã save.
- `Assets/Scripts/Profile/PlayerProfileData.cs`, `PlayerProfileSession.cs`, `PlayerProfileService.cs`, `PlayerProfileStore.cs`, `PlayerStartingProfile.cs`: copy/validation/migration, CompleteDay mutation, autosave/workingDayOpen/journal, nguồn mặc định; bảo toàn save.
- `Assets/Scripts/Core/GameBootstrap.cs`, `DailyGameLoop.InitializeAsync/StartFlowAsync`: startup/resume.
- `Assets/Scripts/Gameplay/DayTreatmentResult.cs`, `TreatmentJournal` và evaluator; `NewspaperResultsPopup.cs`, `NewspaperSettlement.cs`: snapshot/result presentation và Headbar preview, không apply profile lại.
- `Assets/Scripts/Services/DayEndInterstitialService.cs`; `Gameplay/Basement/BasementDefenseService.cs` và data; `Profile/WalterQuest.cs`: hook/event liên quan.
- `Assets/Scripts/Gameplay/SelectPillPopup.cs`, `GivenMedicineSlot.cs`: tham khảo drag/touch, không dùng medicine IDs Office làm Dinner IDs.

Đọc thêm các call site thực tế, không chỉ sửa những file trên. Tách catalog/query, giao dịch profile, flow, scene spawn, UI binder và save; không dồn vào một MonoBehaviour. Bố cục/màu/font/chữ tĩnh thuộc prefab, code chỉ binding nội dung động và hành động. Chưa có code Dinner runtime được viết trong gói bàn giao.

## 7. Kiểm chứng bắt buộc và bàn giao

Dùng save/project test riêng. Hoàn thành meaningful tests cho logic rủi ro cao và native Unity Play Mode cho flow/UI; không coi compile là đã test gameplay.

1. Save mới: stats7/7, đúng1Squirrel+1Potato, giá10; save cũ migration không mất trường/currency, không seed lặp; unknown/newer schema/backup lỗi giữ recovery.
2. Office→cutscene/report→Dinner ngàyN: chưa tăng ngày, chưa decay, chưa các daily event/ads/settlement. Ngày không bệnh nhân cũng vào Dinner.
3. Khởi động lại giữa phiên khám vẫn rollback Open; khởi động lại Dinner giữ đúng stat/gold/kho/slot đã ăn/pending kết quả, không apply lại. Production bootstrap cũng phải resume, không chỉ preview bypass.
4. Touch/mouse drag hợp lệ/sai loại/drop ngoài/slot đã ăn/nhanh lặp, thiếu đồ, stock0, shop thiếu vàng và mua đủ; một người một suất, hai người độc lập; thuốc riêng<8 và ẩn≥8.
5. End day bỏ ăn/ăn1/ăn2/thuốc, clamp/range thresholds; đúng ví dụ6.20/6.45/5.95 ở ngày2. Điện/dirt/quest/rating/ghost/death/reset/ad chỉ ở ranh giới mới, không lặp.
6. Save fail tại Dinner entry/End day, double-click, scene load fail sau ghi thành công, relaunch sau commit: đúng1 lần settlement/tăng ngày/decay; mua đồ Dinner không bị result.GoldAfter ghi đè. Dùng fault injection và store riêng.
7. Wife ít nhất Lv0 và một cấp nâng, không actor đôi/mất rig/stat; target44px, iconstatus30 tròn, pantry2hàng/ôtrống/quantity, scroll horizontal và shop vertical tại360/540/720; native modal close/open và không xuyên input xuống world. Không đổi art/camera/pivot.

Khi xong báo file chính đã sửa, schema/migration và nơi gọi End day mới, danh sách hook đã dời, kết quả test và giới hạn PlayMode/Android thật. Cập nhật đúng phần liên quan trong AGENTS.md/tài liệu, phân biệt runtime đã thực hiện với thiết kế cũ. Không thay toàn bộ AGENTS.md, không tạo Agent khác, không để script authoring tạm trong build.

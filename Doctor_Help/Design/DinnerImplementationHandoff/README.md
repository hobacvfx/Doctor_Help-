# Bàn giao Dinner cho Claude Code

Mở `CLAUDE_CODE_PROMPT.md`, gửi toàn bộ nội dung cho Claude Code đang mở project này. Prompt yêu cầu triển khai gameplay; phần chuẩn bị hiện tại chưa viết gameplay hoặc thay save runtime.

Các bổ sung mới đã chốt và được đưa vào AGENTS.md, JSON thiết kế và prompt:

- End day trong DiningRoom mới chính thức kết thúc ngày. Các event cũ kết ngày chuyển ra sau nút này.
- Cutscene và report vẫn trước Dinner, dùng snapshot phiên khám; không CompleteDay/tăng ngày/quyết toán hoặc chạy quảng cáo ở đây.
- Cả Hunger và Health giảm một lần vào đầu ngày hôm sau, sau End day. Không giảm lúc vào Dinner hoặc resume.
- Thoát giữa Dinner phải tiếp tục đúng bữa tối; End day/save/retry không được cộng/trừ hoặc tăng ngày hai lần.

Quy ước elapsedDays trong prompt: ngày1→2 đã qua1ngày, nên Hunger giảm1.30 và Health giảm1.05. New game ngày1 bắt đầu7/7, không trừ hồi tố. Prompt có ví dụ số để Claude viết kiểm thử.

## Asset đã sẵn trong project

- **12 PNG item rời:** `Assets/Art/Items/Dinner/`. Alpha thật, cạnh dài≤256px, hai kích thước chia4. Squirrel.png256×64 là bản thịt nướng bớt đáng sợ cuối cùng.
- **8 PNG status rời:** `Assets/Art/UI/DinnerStatus/`, 96×96. Prefab tương ứng ở `Assets/Resources/UI/Dinner/Status/`, hiển thị30×30 + tên trắng.
- **5 lớp PNG căn phòng:** `Assets/2D_Assets/House_Prop/DiningRoom/`: nền, bàn+đĩa+nến, ghế trái, ghế phải, tiền cảnh. Giữ custom pivot/transform hiện tại.
- **12 card prefab riêng:** `Assets/Resources/DinnerSupplies/`. Tên/description/giá10/icon đã đặt. ClinicShopItem hiện chỉ là data holder mẫu, không phải cơ chế giao dịch consumable đã code.
- **17 prefab UI:** `Assets/Resources/UI/Dinner/`. Có interface, kho2hàng, shop, target44×44, status và các preview. Mới chuẩn bị `DinnerInventorySlot.prefab` là ô kho88×88 trống có child Item và Quantity để bind dữ liệu.
- **Catalog thiết kế:** `Assets/Data/Dinner/DinnerDesignCatalog.json`. ID, hiệu ứng, giá, tồn kho đầu và kích thước ảnh đã kiểm tra. JSON vẫn `designOnly`, cần Claude triển khai dữ liệu/profile runtime chỉnh Inspector.
- **Scene production:** `Assets/Scenes/DiningRoom.unity`; bố cục người dùng giữ nguyên. **Scene mẫu UI:** `Assets/Scenes/DiningRoom_DesignDemo.unity`. Build Settings đã sửa đường dẫn cũ DiningRoom_Cutscene về DiningRoom, giữ GUID; chưa nối flow.
- **UI khung/nút:** tái sử dụng sprite con CleanClipboardAtlas và PopupActionButton/Headbar có sẵn; không cần cắt ảnh chụp popup hay bake chữ vào ảnh. Asset dùng chung ở manifest/dependency list.

Không cần nhập lại ảnh, đổi GUID hoặc chép từ generated_images. Tất cả ảnh production và .meta nằm trong Assets. Không dùng các ảnh Before hoặc prefab FilledPreview làm dữ liệu khởi tạo.

## File bàn giao và kiểm tra

- `CLAUDE_CODE_PROMPT.md`: task hoàn chỉnh, flow, stat, save/resume, giao dịch, UI, source code cần đọc và tiêu chí kiểm chứng.
- `AssetManifest.json`: đường dẫn, GUID, SHA256, kích thước/alpha/import, vai trò asset và thông số bố cục.
- `UnityDependencies.txt`: phụ thuộc Unity đã resolve bằng AssetDatabase.
- `AssetValidation.txt`: kiểm tra file, metadata, PNG, ASTC, catalog và scene gốc.
- `NativeAssetValidation.txt`: native Unity prefab import/reload trong project thử riêng, không missing script.
- Preview hiện tại: `Design/DinnerDesignDemo/Dinner_Default.png`, `Dinner_FoodPlaced_Preview.png`; validation hình/UI các lượt trước ở `Design/DinnerDesignDemo/`. Thời điểm decay trong tài liệu lịch sử đã bị luật mới thay thế.

Đã kiểm tra asset/import và preview Edit Mode. Chưa có gameplay Dinner, profile Hunger/Health, consume, mua hoặc End day runtime; chưa có kiểm thử flow thực tế hay Android cho phần sẽ giao Claude.

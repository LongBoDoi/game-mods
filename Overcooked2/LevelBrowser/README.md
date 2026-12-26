# LevelBrowser

Duyệt màn custom của **OC2DIYLevel** dạng lưới có ảnh, và chơi liên tiếp các màn ngẫu nhiên mà không phải quay về menu chọn màn sau mỗi ván.

Trước bản 1.2.0 mod tên là **RandomLevel**. Bộ cài gỡ RandomLevel cũ và giữ cấu hình của nó.

1. Vào **More Levels / OVC2DIYLevel**, chọn **Chơi ngẫu nhiên — tất cả màn** ở đầu danh sách các bộ màn.
2. Chọn ô lưu như khi chơi màn DIY thông thường.
3. Trong ván, nhấn **F8** để chuyển ngay sang màn ngẫu nhiên khác. Không hiện bảng điều khiển hay nút bỏ qua trong lúc chơi.
4. Khi màn kết thúc, chỉ hiện một dòng gợi ý **F7 — Về menu chính** ở góc trên bên phải bảng kết quả. Chọn **Continue** bằng phím hoặc tay cầm như bình thường để sang một màn ngẫu nhiên khác. Game vẫn chờ mọi người xác nhận trước khi chuyển màn.
5. **Restart** chơi lại màn hiện tại. Muốn dừng, nhấn **F7** ở bảng kết quả. Gợi ý có màu xám trong lúc chạy hoạt ảnh kết quả và sáng lên khi phím đã sẵn sàng.

**Bỏ qua màn:** chỉ dùng khi ván đang chạy trong chế độ ngẫu nhiên và có ít nhất hai màn hợp lệ. Không ghi điểm hoặc sao cho ván bị bỏ qua; điểm cao đã lưu trước đó vẫn được giữ. Chủ phòng bỏ qua sẽ chuyển cả phòng sang màn mới ngay. Màn đã bỏ qua được tính là đã gặp trong lượt xáo trộn. Mod chặn thao tác skip/restart tiếp theo trong lúc tải và ít nhất 3 giây sau yêu cầu trước.

Mod chọn đều giữa các màn hợp lệ trong tất cả bộ màn mà OC2DIYLevel đã nạp. Mỗi màn xuất hiện một lần trong một lượt xáo trộn; hết lượt sẽ xáo lại, tránh chọn ngay màn vừa chơi ở đầu lượt mới. Nếu chỉ có một màn hợp lệ, Continue sẽ chơi lại màn đó. Các mục trùng tên scene hoặc thiếu file màn sẽ bị bỏ qua.

## Lưới màn chơi

Danh sách bộ màn trong More Levels là lưới thẻ: mỗi bộ có ảnh bìa (ảnh màn đầu tiên có ảnh), tên, phiên bản, tác giả và số màn. Các nút như **Chơi ngẫu nhiên — tất cả màn** nằm thành một hàng ô phía trên. Mở một bộ màn sẽ thấy các màn dạng lưới thẻ có ảnh xem trước thay vì danh sách chữ. Thẻ đầu tiên **Chơi ngẫu nhiên — bộ này** chỉ xáo các màn của bộ đó (không hiện với bộ chỉ có màn Last Frontier). Di chuyển bằng phím mũi tên hoặc tay cầm: trái/phải đi lần lượt, lên/xuống đi theo cột. Ghim, huy hiệu và tìm kiếm của Experience Optimization / Search Tool vẫn dùng được. Thanh tìm kiếm của OC2DIYLevelSearchTool được thu nhỏ vào góc trên bên phải để không che lưới, và chỉ nhận chữ khi đã bấm chọn ô tìm kiếm (trước đây mọi phím bấm trong menu đều bị gõ vào).

Ảnh lấy từ ảnh chụp màn trong file `info_*` của bộ màn, chỉ đọc từng ảnh rồi đóng file ngay. Ảnh thu nhỏ được lưu ở `BepInEx\cache\LevelBrowser\`; lần mở sau đọc từ đây. Khi đổi bộ màn, file cache cũ tự không dùng nữa; xóa thư mục này lúc nào cũng được. Màn không có ảnh chỉ hiện khung tối. Đặt `General.LevelGrid = false` để quay về danh sách của pack (danh sách bộ màn đổi khi mở lại game).

Chọn một màn cụ thể trong menu DIY sẽ trở lại cách chơi thông thường. Chế độ ngẫu nhiên không được lưu qua lần mở game tiếp theo.

## Gắp nguyên liệu bằng đĩa trong màn DIY

Mod sửa hai lỗi khiến một số món chỉ làm được khi hoàn thành món trước rồi mới bày ra đĩa:

- **Bánh mì kẹp:** mỗi bánh nhận và hiện đủ nhân mà các món của màn cần. Ví dụ, **Fly** (tianxin) có hai thùng bánh của hai DLC, game coi là một món nhưng bánh Carnival không nhận dứa và miếng thịt thứ hai của burger Hawaii; ở **Autumn Feast** (pear), bánh Carnival không nhận gà của các phần ăn trên khay. Các nhân không có trong cùng một món thì vẫn không trộn được.
- **Đĩa và chảo, nồi:** cầm đĩa đã có rau tới lấy thịt đã chín thì đĩa nhận thịt, rau không còn bị đổ vào chảo. Chỉ áp dụng khi thức ăn trong chảo đã chín và màn có món gồm cả hai thứ.

Chủ phòng quyết định đĩa và bánh nhận gì, nên chủ phòng cần có mod; người chơi khác cần có mod để thấy đủ nhân trong bánh.

## Cài / gỡ

Cần Overcooked! 2 bản Steam Mono, BepInEx 5 x86 và **OC2DIYLevel 0.10.0** đã cài. Tên người chơi thường gọi là OVC2DIYLevel; tên thư mục và plugin thực tế là OC2DIYLevel. Đây là mod bổ sung, không chứa hay thay thế bộ màn của tác giả khác.

Đóng game rồi chạy từ repo:

```bat
Overcooked2\LevelBrowser\build.cmd
Overcooked2\installer\Install.cmd -Only LevelBrowser
```

Hoặc chọn **LevelBrowser** trong menu bộ cài. DLL được cài vào `BepInEx\plugins\LevelBrowser\LevelBrowser.dll`.

Với gói `Overcooked2-v*.zip` của bản phát hành, giải nén rồi chạy `Install.cmd` và chọn LevelBrowser; `Uninstall.cmd -Only LevelBrowser` gỡ riêng mod này. Game cần đóng khi cài hoặc gỡ.

Gỡ bằng `Overcooked2\installer\Uninstall.cmd -Only LevelBrowser`. Cấu hình nằm ở `BepInEx\config\com.manhl.overcooked2.levelbrowser.cfg`: `General.ExitResultsKey` mặc định **F7**, `General.SkipKey` mặc định **F8**, `General.LevelGrid` mặc định **true**.

Chủ phòng cần cài LevelBrowser; những người tham gia cần cùng bộ màn DIY như trước. Mod dùng chế độ **More Levels**, không điều khiển chế độ Custom Arcade riêng của pack.

## Build và kiểm tra

```bat
dotnet build Overcooked2\LevelBrowser\LevelBrowser.csproj -c Release
powershell -NoProfile -File Overcooked2\tests\CheckLevelBrowser.ps1
```

Thêm `-p:GameDir="D:\Games\Overcooked! 2"` khi build nếu game ở nơi khác. Script kiểm tra DLL đối chiếu tham chiếu, điểm hook và các trường private với game và pack đã cài; các kiểm tra này không thay thế kiểm thử trong game.

Checklist trong game:

- Menu More Levels có đúng một nút ngẫu nhiên, có thể chọn bằng bàn phím và tay cầm; hủy chọn ô lưu rồi chọn màn cụ thể vẫn hoạt động bình thường.
- Danh sách bộ màn: thẻ có ảnh bìa, tên, phiên bản, tác giả, số màn; hàng nút ở trên; chữ không tràn khỏi thẻ.
- Mở một bộ màn: lưới thẻ có ảnh, chọn bằng bàn phím, tay cầm và chuột; cuộn theo thẻ đang chọn. Chọn một thẻ rồi chọn ô lưu thì màn tải bình thường. Thẻ **Chơi ngẫu nhiên — bộ này** chỉ ra màn của bộ đó. Tắt `LevelGrid` thì trở lại danh sách chữ.
- Chơi xong hai màn liên tiếp: Continue chuyển thẳng sang màn khác, điểm và sao vẫn lưu vào ô đã chọn.
- Gợi ý **F7 — Về menu chính** tự hiện khi bảng kết quả xuất hiện; không có khung menu, nút bấm hay thông tin bổ sung. F7 chỉ có hiệu lực sau khi hoạt ảnh kết quả hoàn tất. Vào màn mới thì gợi ý ẩn.
- Với Chef Cam ở chế độ nhiều màn hình, gợi ý F7 hiện ở góc trên bên phải của mọi màn hình có người chơi, không chỉ màn hình chính.
- Restart tại bảng kết quả và Restart trong menu tạm dừng giữ nguyên màn; không tiêu thụ thêm màn trong lượt ngẫu nhiên.
- Không có bảng điều khiển của LevelBrowser trong lúc chơi; F8 vẫn chuyển thẳng sang màn khác, không hiện bảng kết quả hay ghi điểm cho ván dở. Thử cả khi đang tạm dừng.
- Bấm F8 nhiều lần hoặc Restart ngay sau F8 chỉ tải một lần; sau khi màn mới bắt đầu và hết thời gian chờ, có thể bỏ qua tiếp.
- F7 ở bảng kết quả trở về menu; ván chơi thông thường tiếp theo hoạt động như trước.
- Online: host bật ngẫu nhiên, client không cần LevelBrowser; chờ mọi người Continue rồi cả phòng cùng vào một scene, giữ nguyên người chơi.

## Luồng chuyển màn

Lưới gắn vào `DIYLevelEntryUI.AddUI`, `AddLevelSetButton`, `OnLevelSetSelected` và `AddLevelButton`, tắt layout dọc của menu và tự xếp các nút của pack thành thẻ. Nút vẫn là của pack, nên chọn màn vẫn qua `OnLevelSelected`. Ảnh tìm bằng cách đọc trực tiếp bảng asset của file `info_*` (`BundleIndex`), sau đó chỉ nạp đúng Sprite đó; mọi việc nạp ảnh dừng khi hộp chọn ô lưu mở hoặc khi chọn màn, để DIYLevel FastInit tải bộ màn mà không đụng file đang mở.

Mod thêm nút vào `DIYLevelEntryUI.AddUI` và mở bộ chọn ô lưu sẵn có qua `OnLevelSelected`. Sau đó một postfix của `ServerCampaignFlowController.GetNextScene` trả về scene ngẫu nhiên cùng trạng thái `LoadKitchen → RunKitchen` mà pack dùng. Game giữ trách nhiệm chờ mọi người, dừng đồng bộ, gửi tiến độ và tải scene qua mạng; hook tải scene của OC2DIYLevel cập nhật cấu hình màn cho từng máy.

OC2DIYLevel hỏi `GetNextScene` trước để kiểm tra có cần về StartScreen hay không; game hỏi thêm một lần để thực sự tải. Kết quả được giữ theo flow controller để hai lần hỏi trả cùng một màn. Khi có yêu cầu Restart, scene hiện tại luôn được ưu tiên.

Skip giữa ván dừng đồng bộ như thao tác Restart của game, rồi gọi `DIYLevelAssetBundleManager.LoadLevelServer` với scene ngẫu nhiên kế tiếp. Luồng kết thúc ván và ghi kết quả không chạy. Chỉ controller đang trong round của scene hiện tại được phép yêu cầu skip; controller cũ bị khóa cho tới khi scene được thay thế.

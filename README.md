# Umi Link for Codex

**Dùng chung cuộc trò chuyện Codex trên Windows và Android qua USB, Wi-Fi hoặc Internet.** Mở dự án trên điện thoại, gửi tiếp vào đúng chat trên PC, xem lệnh và trả lời câu hỏi của Codex. Trên Windows, mục **Điện thoại** cho phép xem và điều khiển Android.

| Chat mới | Thanh bên | Đọc hội thoại |
| --- | --- | --- |
| ![Chat mới](docs/preview/android.png) | ![Thanh bên theo dự án](docs/preview/android-drawer.png) | ![Đọc hội thoại](docs/preview/android-reader.png) |

Ảnh minh họa dùng dữ liệu mẫu hoặc chỉ giữ vùng điều khiển trên thiết bị thật. Kết quả đo trên máy thật nằm trong [biên bản kiểm thử](docs/KIEM-THU.md).

## Tải Umi Link

[**Cài đặt Windows x64**](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink-Setup-x64.exe) · [**Android 8 trở lên**](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink.apk) · [Bản ZIP](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink-Windows-x64.zip) · [Lịch sử phát hành](https://github.com/TDUmii/UmiLink/releases) · [Bảo mật](SECURITY.md)

**Cài trên điện thoại mới** — Trên PC, chọn **Tổng quan → Tải app Android**. Dùng camera điện thoại quét [mã tải APK](docs/preview/windows-android.png). Mã này chỉ chứa liên kết GitHub công khai và không cấp quyền truy cập PC.

Đang dùng 1.3? Cập nhật cả hai máy rồi mở ứng dụng cùng mạng Wi-Fi hoặc qua USB một lần để đăng ký khóa mới. Nên làm trước khi mang điện thoại đi xa. Không gỡ bản cũ nếu muốn giữ cấu hình.

## Dùng ngay

1. Mở **UmiLink-Setup-x64.exe** trên Windows x64. Chọn thư mục cài và lối tắt. Cần Edge WebView2 và phiên Codex đã đăng nhập. Umi Link tìm Codex đi kèm ChatGPT trên Windows trước, sau đó tìm bản cài riêng. Bộ cài đã kèm .NET và APK.
2. Trên Android, mở **UmiLink.apk** đã tải và xác nhận cài đặt. Nếu đã cho phép gỡ lỗi USB, bạn cũng có thể cài qua **Tổng quan → Cáp USB → ⋯** trên PC.
3. Chọn **Ghép thiết bị** trên PC và **Kết nối → Mã ghép và QR** trên điện thoại. Quét QR bằng camera PC, chọn ảnh QR hoặc nhập 6 số. Với kết nối trực tiếp, có thể chọn PC từ danh sách hoặc nhập IP điện thoại. PC dùng Ethernet được nếu hai máy cùng mạng nội bộ. Chỉ xác nhận khi mã kiểm tra 8 ký tự khớp trên cả hai màn hình.
4. Trong **Dự án** trên PC, bật **Đồng bộ thanh bên Codex** nếu muốn xem toàn bộ lịch sử cục bộ. Có thể chỉ chia sẻ từng thư mục. Quyền sửa tệp do PC đặt riêng.
5. Muốn gửi vào cùng chat trên cả hai máy, cập nhật Umi Link trên Windows và Android. Vào **Thiết bị** trên Windows, bật **Toàn quyền Codex** dưới đúng điện thoại tin cậy. Khi đó, điện thoại có thể yêu cầu Codex thực hiện mọi thao tác mà phiên Desktop được phép làm, kể cả ngoài thư mục dự án. Xem [quyền của từng máy](SECURITY.md#dữ-liệu-và-quyền).
6. Trên Android, cho phép thông báo nếu muốn nhận câu hỏi khi dùng ứng dụng khác. Trong **Tổng quan** trên PC, công tắc **Câu hỏi từ Codex Desktop** cho phép nhận thêm biểu mẫu đang mở trong Codex Desktop.

![Tổng quan Umi Link trên Windows](docs/preview/windows.png)
Sau khi ghép, Umi Link có thể [chạy ở khay hệ thống](docs/HUONG-DAN.md#umi-link-chạy-nền-trên-windows). Điện thoại gửi tin và nhận trạng thái mà vẫn giữ nguyên cửa sổ đang dùng trên PC. Muốn thay đổi quyền, vào **Cài đặt → [Quyền trên PC](docs/HUONG-DAN.md#quyền-trên-pc)** trên Android. Quyền mới cần xác nhận trên Windows.

## Từ điện thoại đến đúng PC

- **Chọn PC** bằng nút hai mũi tên trên thanh bên hoặc **Kết nối → Đổi PC**. Đặt tên riêng như Máy nhà và Văn phòng. Chọn Internet trên máy đã cấp quyền từ xa, Wi-Fi nếu đang cùng mạng, hoặc Tự động. Mỗi PC nhớ đường truyền riêng. Tại một thời điểm điện thoại điều khiển một PC.
- **Trạng thái máy** cho biết PC đang dùng và PC nào đã xác minh trực tuyến. Kiểm tra chạy trong bảng chọn máy. Nếu mạng tính phí, chạm **Kiểm tra Internet** để kiểm tra một lần.
- **Ghim trên điện thoại** bằng cách nhấn giữ chat. Mục **Đã ghim** tách theo PC. Mục **Ghim từ Codex** giữ các ghim đọc từ Desktop.
- **Dữ liệu di động** trong Cài đặt cho biết dung lượng ước tính dùng chung cho các PC. Chọn mức MB hoặc GB để cảnh báo ở 80% và tạm dừng trước khi hết ngân sách. Không cần quyền hệ thống mới.
- **Gửi thêm yêu cầu** khi chat đang chạy. Umi Link kiểm tra lại tin chờ sau khi câu hỏi đóng và tự đánh thức các chat rảnh. Nếu có nút **Chuyển hướng** bên cạnh tin đầu, bạn cũng có thể yêu cầu xử lý tin đó từ điện thoại.
- **Hẹn nhiều chat cùng giờ** từ điện thoại hoặc PC. Windows tự chuyển từng tin vào đúng chat và đánh thức chat rảnh dưới nền. Bạn có thể tiếp tục làm việc ở cửa sổ khác. [Xem cách hẹn gửi](docs/HUONG-DAN.md#hẹn-gửi).
- **Đổi cấu hình khi đang chạy** bằng cách chạm tên model phía trên hoặc kéo thanh suy luận bên cạnh ô nhập. Chạm ⚡ để bật Fast, ∞ để bật Liên tục. Thả tay để lưu, chạm ra ngoài để đóng. Mức hỗ trợ tùy mô hình và phiên Codex trên PC.
- **[Tác vụ nền](docs/HUONG-DAN.md#xóa-lưu-trữ-và-khôi-phục-dưới-nền)** xử lý tối đa 50 chat mỗi nhóm. Sau khi PC nhận việc, bạn có thể rời app. Xem tiến độ, dừng phần còn lại hoặc kiểm tra các mục chưa rõ. Xóa cần xác nhận, tác động đến chat gốc và có thể bao gồm cả chat con.
- **Ảnh và video** chỉ tải khi chạm. Xem video dưới 200 MB, tua hoặc xoay ngang. Bản xem tạm được giải phóng khi đóng hoặc rời app. Trong **Cài đặt → Ảnh và video**, quyền tải qua mạng tính phí mặc định tắt riêng cho ảnh và video.
- **Terminal** cần bật riêng trong **Thiết bị** trên PC. Mỗi dòng lệnh phải được duyệt trên máy nhận. Windows chạy PowerShell bằng tài khoản thường, Android chạy trong tiến trình cách ly.
- **Hạn mức** hiển thị tổng Cockpit khi có dữ liệu. Chạm tổng để xem phần trăm, giờ hồi và thời gian còn lại của từng tài khoản cho cả 5 giờ và tuần. Nếu thiếu, app hỏi phiên Codex hiện tại và gắn nhãn **Cá nhân** khi nhận được hạn mức.

| Chọn PC | Ghim theo máy | Ngân sách hằng tháng |
| --- | --- | --- |
| ![Đã xác minh PC trên Wi-Fi khi dùng Internet](docs/preview/android-computers.png) | ![Chat ghim theo máy](docs/preview/android-pins.png) | ![Ngân sách di động](docs/preview/android-budget.png) |

## Một ứng dụng cho cả hai kiểu điện thoại

- **Chỉ cần chat** — Cài APK, ghép qua Wi-Fi và dùng Codex. Không cần root, gỡ lỗi USB, Trợ năng, camera điện thoại, thông báo hay quyền đọc toàn bộ tệp. [Android](https://support.google.com/android/answer/9457058?hl=vi) vẫn yêu cầu xác nhận khi cài APK ngoài cửa hàng. Nếu thiết bị áp dụng [Tự động chặn của Samsung](https://www.samsung.com/vn/support/mobile-devices/protect-your-galaxy-device-with-the-new-auto-blocker-feature/), chính sách đó có thể chặn cài APK.
- **Muốn giữ kết nối** — Mở **Cài đặt → Quyền và kết nối nền**. Mục này cho biết tình trạng pin, thông báo và khóa ứng dụng, có lối vào phần tự khởi chạy trên các máy Xiaomi tương thích. Kiểm tra root chỉ chạy sau khi bạn bấm và xác nhận trên điện thoại.
- **Quản lý dung lượng** — Chọn [Cài đặt → Bộ nhớ tạm](docs/HUONG-DAN.md#bộ-nhớ-android). Umi Link kiểm tra khi mở và mỗi 6 giờ trong phiên. Tệp tạm vượt 24 MB sẽ được dọn. Lịch sử chat nằm trên PC. Android 10 trở lên còn dọn được các APK cũ do bộ cập nhật của ứng dụng tạo.
- **Muốn xem điện thoại trên PC** — Chọn **Điện thoại → Umi Link** và xác nhận trên Android mỗi lần chiếu. Để điều khiển, bật thêm Trợ năng và cho phép chạm trong phiên. Có thể dùng scrcpy nếu đã cấp quyền ADB.

| Tìm PC | Mã ghép trên Android | Quản lý quyền |
| --- | --- | --- |
| ![Tìm PC](docs/preview/android-connect.png) | ![Mã ghép mẫu đã vô hiệu](docs/preview/android-pair.png) | ![Quản lý quyền trên điện thoại](docs/preview/android-security.png) |

![Quét QR bằng PC](docs/preview/windows-qr.png)

## Xem và điều khiển PC từ Android

Từ bản 1.11.0, bật **Thiết bị → Màn hình PC** cho đúng điện thoại trên Windows. Trên Android, mở **Kết nối → Màn hình PC** hoặc chạm biểu tượng màn hình ở đầu trang **Theo dõi PC**. Chọn **Chỉ xem** hoặc **Điều khiển** rồi chạm **Bắt đầu**. Cần cùng mạng nội bộ hoặc cáp USB. PC có thể dùng Ethernet.

![Ví dụ điều khiển PC từ điện thoại nằm ngang](docs/preview/android-screen-live.png)

Chạm để nhấp, giữ để nhấp phải, vuốt dọc để cuộn và dùng hai ngón để thu phóng. Có nút kéo thả, nhập chữ, đổi màn hình và chỉnh độ nét. Chạm **Dừng** trên một trong hai máy để kết thúc. [Hướng dẫn thao tác và giới hạn](docs/HUONG-DAN.md#màn-hình-pc)

## Theo dõi PC trên Android

Sau khi kết nối, vuốt mở thanh bên Codex rồi chạm **Theo dõi PC**, hoặc chọn **Theo dõi** ở thanh dưới. Bật toàn màn hình nếu muốn đặt điện thoại cạnh bàn phím. Chạm vào hạn mức để xem giờ hồi, kể cả khi có nhiều tài khoản. Không cần cài trình điều khiển màn hình, root hay cấp Trợ năng.

![Màn hình theo dõi khi đặt ngang](docs/preview/android-monitor-wide.png)

- **Trên PC**, chọn **Tổng quan → Giao diện Theo dõi**. Xem trước ngang hoặc dọc, chọn một trong năm kiểu và sáu bảng màu hoặc tự chỉnh RGB, HEX. Bấm **Áp dụng** để cập nhật điện thoại đang kết nối. Mỗi PC lưu lựa chọn riêng.
- **Trên điện thoại**, chạm biểu tượng lưới ở đầu trang hoặc mở **Cài đặt → Theo dõi PC**. Chọn **Sắp xếp tiện ích**, kéo tay nắm để đổi vị trí, kéo góc để đổi cỡ rồi chọn **Lưu**. Bố cục dọc và ngang được lưu riêng cho từng PC.
- **Tiết kiệm pin** bật sẵn. Cập nhật mỗi 4 giây và để Android tự tắt màn hình. Có thể bật riêng **Giữ sáng khi toàn màn hình**.
- **Âm thanh** mặc định tắt quyền điều khiển. Vào **Thiết bị → Âm thanh PC** cho đúng điện thoại. Chạm biểu tượng loa hoặc mic để đổi trạng thái thiết bị mặc định trên Windows. Biểu tượng gạch chéo cho biết thiết bị đang tắt tiếng.
- **Bài đang phát** hiện tên, nghệ sĩ và tiến độ khi ứng dụng phát nhạc cung cấp thông tin cho Windows. Cần quyền **Âm thanh PC** và chia sẻ thông số qua Wi-Fi nội bộ hoặc USB. Chạm vào bài để xem tên đầy đủ và chọn một trong bốn kiểu. PC có thể tắt riêng **Cài đặt → Bài đang phát**.
- **Chụp** lưu một ảnh PNG gồm tất cả màn hình vào **Ảnh → Screenshots** trên Windows. Cấp **Chụp màn hình PC** một lần cho đúng điện thoại trong **Thiết bị**. Umi Link chỉ báo kết quả trên điện thoại.
- **Pin điện thoại** nằm ở góc phải khi xem toàn màn hình, kèm biểu tượng tia sét khi sạc. Ô **Pin PC** hiển thị riêng nếu máy tính có pin.
- **Dữ liệu** chỉ cập nhật khi mở trang. Trên mạng tính phí, ứng dụng xin phép riêng cho lần xem. Có thể tắt chia sẻ thông số máy và hạn mức độc lập trên PC.

[Xem đủ năm kiểu và cách sử dụng](docs/HUONG-DAN.md#theo-dõi-pc) · [Bộ chỉnh màu trên Windows](docs/preview/windows-monitor.png)

## Kết nối khi ở xa

1. Trên PC mới, mở **Tổng quan → Đường truyền → Dùng từ xa**. Ghép điện thoại qua USB hoặc Wi-Fi và đối chiếu mã trên cả hai máy.
2. Chọn đúng điện thoại đang kết nối, bấm **Bật Internet cho máy này**. Đợi **Đã lưu khóa trên điện thoại**, sau đó **Đường truyền đã xác minh**. Không cần cấu hình NAT hoặc mở cổng đến trên router.
3. Trên Android thử **Kết nối → Internet** trước khi ra ngoài. Chuyển lại **Tự động** để ưu tiên USB, Wi-Fi rồi đến Internet.
4. Muốn khóa, ngủ, khởi động lại hoặc tắt PC, bật thêm **Nguồn PC** trong **Thiết bị**. Trên điện thoại, mở thanh bên, chạm biểu tượng nguồn và xác thực trên Android.
5. Nếu để **Lenovo Yoga Book YB1-X90F** cắm USB ở nhà, bật **Cho Yoga Book ngủ từ xa** trong tùy chọn USB của Umi Link trên PC. Từ điện thoại đã có quyền nguồn, chọn **Kết nối → Yoga Book → Cho ngủ**. PC vẫn hoạt động. [Xem cách liên kết và kiểm tra trạng thái](docs/HUONG-DAN.md#cho-yoga-book-ngủ-từ-xa).

![Đăng ký điện thoại để dùng từ xa](docs/preview/windows-remote-guide.png)

Đường hầm tự mở cùng ứng dụng PC. Nút **X** giữ đường hầm nếu bật thu nhỏ xuống khay. **Cài đặt → Thoát ứng dụng** ngắt đường hầm. PC phải đang bật và có mạng. Không thể đánh thức hoặc bật lại PC qua đường hầm đã ngắt.

| Kết nối trên Android | Nguồn PC |
| --- | --- |
| ![Chọn đường truyền](docs/preview/android-connection.png) | ![Điều khiển nguồn](docs/preview/android-power.png) |

![Quyền theo điện thoại](docs/preview/windows-devices.png)

Địa chỉ nhanh dùng [Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/), dịch vụ thử nghiệm có địa chỉ thay đổi và không cam kết thời gian hoạt động. Tên miền mới có thể cần vài phút để hoạt động. Có thể dùng tên miền riêng với đường hầm TCP đã cấu hình. Xem [hướng dẫn Internet, quyền và dữ liệu](docs/HUONG-DAN.md#truy-cập-qua-internet).

## Cập nhật

Trên Windows, vào **Tổng quan → Cập nhật** để kiểm tra và tải. Bản cài mới tự kiểm tra mỗi 12 giờ. Ứng dụng giữ lựa chọn cũ khi nâng cấp. Nếu có bản mới, bạn có thể xem, để sau hoặc **Bỏ qua bản này**. Lần kiểm tra thủ công vẫn cho tải bản đã bỏ qua. Trên Android, chọn **Cài đặt → Cập nhật ứng dụng**. Bạn quyết định khi nào tải và cài.

Hai bản dùng cùng một danh mục phát hành có chữ ký. Windows kiểm tra ZIP trước khi cho phép mở lại. Android xác minh APK, lưu vào **Tải xuống** rồi để bạn mở tệp và xác nhận cập nhật bằng trình cài đặt của hệ thống. [Xem cách xác minh](SECURITY.md#cập-nhật).

![Cập nhật có thể bỏ qua trên Windows](docs/preview/windows-available.png)

## Tìm nhanh

| Việc cần làm | Vị trí |
| --- | --- |
| Tìm hội thoại, đổi dự án, xem kho lưu trữ | Vuốt từ trái sang phải hoặc bấm nút hai gạch ở góc trên |
| Gửi vào đúng chat trên PC | Mở **Dự án** hoặc **Gần đây**, chọn cuộc trò chuyện có nhãn **Codex PC** rồi gửi |
| Xem phần mới trong khi đọc tin cũ | Chạm **Xem cập nhật** phía trên ô nhập. Vuốt dọc trên bảng để cuộn chat và kéo ngang để xem cột tiếp theo |
| Đặt giờ, đổi nội dung hoặc hủy | Chạm **Hẹn gửi** trên ô nhập. Biểu tượng đồng hồ ở thanh bên mở tất cả lịch của điện thoại |
| Đổi mô hình và mức suy luận | Chạm tên model ở đầu chat. Kéo thanh mức hoặc chạm **∞ Liên tục** bên cạnh ô nhập |
| Bật hoặc tắt Fast | Bấm tia sét cạnh mức suy luận. Chọn **Fast** hoặc **Tiêu chuẩn** |
| Đọc lệnh, thời gian và kết quả | Bấm dòng terminal trong chat. Mở nhóm hoạt động nếu có nhiều lệnh |
| Chọn ảnh, nhập bằng giọng nói | Nút **+** hoặc mic nếu Android có trình nhận giọng nói |
| Chỉnh cỡ chữ, tìm tin đã tải, ẩn hoặc hiện lệnh | Nút **⋯** trong chat |
| Xem tổng 5 giờ, tuần và tok/s | Chạm thanh **Tổng nhóm** |
| Trả lời Codex | Chạm thẻ phía trên ô nhập, **Cần phản hồi** ở thanh bên hoặc thông báo Android. Chọn đáp án hoặc tự viết rồi bấm **Gửi trả lời** |
| Bật hoặc tắt thông báo câu hỏi | Thanh bên → **Cài đặt → Báo khi cần phản hồi** |
| Chuyển USB, Wi-Fi và Internet | Mở thanh bên → tên PC ở dưới cùng → **Đường truyền** |
| Xem và điều khiển điện thoại trên Windows | **Điện thoại → USB → Mở màn hình**, hoặc chọn **Umi Link** qua mạng |
| Ngừng cho phép | Tắt từng quyền, tạm dừng kết nối hoặc hủy ghép trong **Thiết bị** trên Windows |

| Câu hỏi trong chat | Chọn hoặc gõ đáp án | Liên tục và Fast |
| --- | --- | --- |
| ![Câu hỏi trong chat](docs/preview/android-request.png) | ![Trả lời Codex](docs/preview/android-reply.png) | ![Mức suy luận](docs/preview/android-modes.png) |

| Hẹn gửi | Hoạt động trong chat | Chi tiết lệnh |
| --- | --- | --- |
| ![Hẹn gửi vào cuộc trò chuyện](docs/preview/android-schedule.png) | ![Hoạt động](docs/preview/android-activity.png) | ![Kết quả lệnh](docs/preview/android-terminal.png) |

[Hướng dẫn đầy đủ và cách xử lý lỗi](docs/HUONG-DAN.md) · [Kết quả kiểm thử](docs/KIEM-THU.md) · [Thay đổi](CHANGELOG.md) · [Thành phần sử dụng](THIRD-PARTY.md)

## Giới hạn cần biết

- Để dùng đồng bộ nhanh, cập nhật cả hai máy lên 1.6.0 hoặc mới hơn. Ứng dụng theo dõi thay đổi nội dung của chat đang mở và dấu hiệu lượt chạy trong danh sách. Khi đổi mạng hoặc thiếu dữ liệu, ứng dụng kiểm tra lại lịch sử trên PC.
- [Dùng chung chat](docs/HUONG-DAN.md#tiếp-tục-chat-đang-có-trên-pc) cần Codex Desktop hỗ trợ hàng đợi. Để tự chuyển hướng vào lượt Desktop, PC cần hiện đúng chat ở trước cùng. Bạn có thể xác nhận riêng trên điện thoại khi cửa sổ Codex đang ở phía sau nhưng vẫn hiện đúng nút. Tin nhắn thường không trả lời hay bỏ qua biểu mẫu. [Xem cách trả lời câu hỏi](docs/HUONG-DAN.md#nguồn-câu-hỏi). Quyền chạy lệnh do phiên Desktop quyết định.
- [Hẹn gửi](docs/HUONG-DAN.md#hẹn-gửi) cần PC thức và Umi Link đang chạy. Từ bản Windows 1.10.1, bạn không cần mở từng chat rảnh khi đến giờ. Nếu Desktop đang bận và không thể chuyển hướng, tin vẫn chờ đến lượt. Khi mở lại Umi Link sau giờ hẹn, tin chưa chuyển được đánh dấu **Lỡ hẹn**. Khi Codex xác nhận đã nhận tin, lịch tự biến mất trên cả PC và điện thoại.
- Android báo câu hỏi và yêu cầu xác nhận khi được bật. Không báo mỗi khi Codex trả lời xong. Với thao tác xóa có thể chọn riêng **Báo khi xong**. Dòng trạng thái kết nối nền có nút **Ngắt kết nối**.
- Điện thoại và PC xác thực chứng chỉ của nhau qua TLS. Khi bật Internet, lớp TLS bên trong đi qua kết nối WebSocket bảo mật và Cloudflare Tunnel. Nếu bật tự tìm, ntfy.sh nhận một bản tin mã hóa chứa địa chỉ cùng mốc thời gian. Các dịch vụ trung gian vẫn có thể thấy thông tin kết nối như địa chỉ IP và thời điểm kết nối. Việc gửi yêu cầu, ảnh và sử dụng công cụ của Codex vẫn theo tài khoản, nhà cung cấp và thiết lập trên PC. Trình nhận giọng nói do Android cung cấp có thể dùng mạng.
- Chỉ ghép máy mình tin cậy. Ở chế độ cơ bản, lượt do Umi Link xử lý tuân theo quyền thư mục. Khi cấp Toàn quyền Codex, hãy kiểm tra riêng quyền của phiên Desktop. Quyền **Màn hình PC** có thể để lộ mọi nội dung trên màn hình được chọn và cho phép thao tác trong các ứng dụng khác. Chỉ bật cho điện thoại cá nhân.
- Umi Link là ứng dụng độc lập. Không sửa bộ cài Codex, tài khoản Cockpit, thiết lập tự khởi động Windows hay quy tắc tường lửa.

## Dành cho người phát triển

Mã nguồn gồm ứng dụng WPF và WebView2 trong `host/`, giao diện React và TypeScript trong `ui/`, ứng dụng Java Android trong `android/`. Trình đóng gói sử dụng PowerShell 7.2 trở lên trên Windows x64, .NET 10 SDK, Node.js 22 trở lên, Rust ổn định từ 1.85 và Cargo cho Windows x64, JDK 17, Android SDK Platform 35, Build Tools 35.0.0 và [Inno Setup 6](https://jrsoftware.org/isdl.php). Nếu trình biên dịch ở vị trí khác, đặt biến môi trường `UMI_ISCC` đến `ISCC.exe` chính thức. Đặt `ANDROID_SDK_ROOT` và `JAVA_HOME` theo máy. Kịch bản Android tải Java-WebSocket cùng SLF4J từ Maven Central và kiểm tra SHA-256 trước khi dùng. Các lệnh bên dưới chạy từ gốc dự án.

```powershell
npm ci --ignore-scripts
npm run build
cargo test --release --locked --manifest-path native/Cargo.toml
cargo build --release --locked --manifest-path native/Cargo.toml
dotnet restore .\tests\UmiLink.Tests.csproj --locked-mode
dotnet test .\tests\UmiLink.Tests.csproj -c Release --no-restore
npm test
npm run preview
.\scripts\android.ps1
.\scripts\release.ps1
```

Bộ kiểm tra giao diện chạy headless với Edge có sẵn, trình duyệt chỉ định bởi `UMI_BROWSER` hoặc Chromium của Playwright. `npm run preview` tạo ảnh từ dữ liệu giả trong `.local/previews`. Ứng dụng phát hành chỉ tải tài nguyên giao diện đã đóng gói. Bộ cài chỉ chứa khóa xác minh công khai, không chứa khóa ký riêng. Ảnh trong thư mục tài liệu dùng dữ liệu mẫu.

Bản Android được ký cục bộ. Lần đầu chạy, kịch bản tạo khóa trong thư mục riêng `%USERPROFILE%\.umilink-signing`. Mật khẩu được bảo vệ bằng Windows DPAPI cho người dùng hiện tại. Giữ bản sao lưu khóa và thông tin khôi phục an toàn, tách khỏi Git. Cần cùng chứng chỉ để cập nhật APK đã cài. Bản Windows chưa có chữ ký Authenticode.

`scripts/release.ps1` tạo bộ cài Windows, ZIP cập nhật và APK cục bộ. Một bản tự dựng sử dụng chứng chỉ riêng của người dựng nên không thể cài đè APK chính thức nếu khác chứng chỉ. Kho này không cấp quyền phát hành bản cập nhật chính thức. Tệp `art/update-public.txt` chỉ dùng để xác minh chữ ký.

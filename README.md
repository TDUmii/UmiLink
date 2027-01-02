# Umi Link for Codex

**Dùng Codex trên PC Windows từ điện thoại Android.** Bạn có thể đọc hội thoại, gửi yêu cầu và trả lời câu hỏi của Codex khi ngồi cạnh PC hoặc khi đang ở ngoài bằng 4G/5G.

[**Tải bộ cài Windows x64**](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink-Setup-x64.exe) · [**Tải APK Android**](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink.apk) · [Bản ZIP Windows](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink-Windows-x64.zip) · [Các bản phát hành](https://github.com/TDUmii/UmiLink/releases)

[Máy mới và tài khoản riêng](#tải-umi-link) · [Ghép lần đầu](#dùng-ngay) · [Dùng 4G/5G ngoài nhà](#kết-nối-khi-ở-xa) · [Khắc phục sự cố](#nếu-chưa-kết-nối-được) · [Bảo mật](SECURITY.md)

> **Trước khi ra ngoài, hãy ghép hai máy một lần tại chỗ.** Bạn cần điện thoại và PC cùng mạng nội bộ hoặc cắm cáp USB dữ liệu. Sau khi cấp quyền Internet, điện thoại dùng được mạng khác. PC phải còn thức, có mạng và chạy Umi Link.

## Tải Umi Link

### Cài trên máy mới bằng tài khoản của bạn

1. **Trên Windows x64**, đăng nhập vào hồ sơ Windows của chính bạn. Cài [ChatGPT cho Windows](https://learn.chatgpt.com/docs/windows/windows-app), mở **Codex**, đăng nhập bằng tài khoản có quyền sử dụng Codex và kiểm tra bạn có thể bắt đầu một chat trên PC.
2. Tải và chạy **UmiLink-Setup-x64.exe** bằng chính hồ sơ đó. Bộ cài đã kèm .NET. Bạn không cần cài bộ công cụ lập trình, Cockpit Tools hay đăng nhập GitHub. Nếu Windows thiếu thành phần giao diện, cài [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/#download) rồi mở lại Umi Link.
3. Trong **Umi Link → Cài đặt → Codex trên máy tính**, kiểm tra nguồn Codex và số mô hình. Nếu bạn vừa đăng nhập hoặc vừa cài Codex, chọn **Kết nối lại**. Umi Link ưu tiên Codex đi kèm ứng dụng trên Windows, sau đó mới tìm bản cài riêng.
4. **Trên Android 8 trở lên**, tải và cài **UmiLink.apk** từ liên kết đầu trang. Bạn cũng có thể bấm **Tổng quan → Tải app Android** trên PC rồi dùng camera điện thoại quét [QR tải APK](docs/preview/windows-android.png). Nếu Android yêu cầu, chỉ cấp quyền cài cho ứng dụng đang mở APK và tắt lại sau khi cài.

**Máy mới dùng dữ liệu của người cài.** Umi Link tạo danh tính mới trong hồ sơ Windows, một thư mục riêng ở chế độ chỉ đọc và danh sách điện thoại trống. Internet mặc định tắt. Bản phát hành không kèm phiên đăng nhập Codex, lịch sử trò chuyện, thiết bị đã ghép hay địa chỉ truy cập riêng của tác giả. Không cần chép thư mục `.codex`, `.umilink`, khóa hoặc tệp thiết lập từ máy khác.

> Nếu nhiều người dùng chung máy, hãy tạo **hồ sơ Windows riêng cho mỗi người**. Đổi tài khoản ChatGPT trong cùng hồ sơ Windows không xóa thiết bị đã ghép hoặc dữ liệu Codex lưu cục bộ. Trước khi bàn giao máy, vào **Thiết bị → Hủy ghép**. Gỡ rồi cài lại Umi Link trong cùng hồ sơ vẫn giữ dữ liệu.

## Dùng ngay

### Ghép điện thoại với PC lần đầu

Chọn bước 1 hoặc 2, sau đó làm tiếp bước 3 và 4. Dùng Wi-Fi nếu bạn không muốn bật gỡ lỗi trên điện thoại.

1. **Qua Wi-Fi** · Nối hai máy vào cùng mạng riêng. PC có thể cắm dây Ethernet. Trên PC bấm **Ghép thiết bị**. Trên Android mở **Kết nối → Mã ghép và QR**. Nhập **6 số** trên PC hoặc chọn **Quét QR → Bật camera** để PC đọc mã trên điện thoại. Không cần bật gỡ lỗi USB.
2. **Hoặc qua USB** · Nếu mạng khách chặn các thiết bị liên lạc với nhau, dùng cáp dữ liệu. Trên PC, mở **Tổng quan → Cáp USB → ⋯**. Nếu thiếu Android Platform Tools, xem điều khoản của Google rồi chọn **Đồng ý và tải**. Bật **Gỡ lỗi USB** trong tùy chọn nhà phát triển Android và chỉ cho phép PC của bạn. Mở **Ghép thiết bị** trên PC, chọn **USB** và tên PC trong **Kết nối** trên Android.
3. **Với cả hai cách**, so sánh **mã kiểm tra 8 ký tự**. Khi trùng nhau, bấm **Khớp mã, cho phép** trên PC và **Hai mã trùng nhau** trên điện thoại. Nếu khác mã, hủy yêu cầu.
4. Đợi PC báo **Đã kết nối** đúng điện thoại. Thử mở **Hội thoại** trên Android. Trên PC, vào **Dự án → Chọn thư mục** để chia sẻ từng thư mục bạn cần. Muốn xem thanh bên và lịch sử cục bộ, bật **Đồng bộ thanh bên Codex** ở mục **Dự án**.

**Phân biệt hai mã QR** · Mã trên PC dùng để tải APK. Mã trên điện thoại dùng để ghép. Luôn dùng mã đang hiển thị trong ứng dụng của bạn, không dùng mã trong ảnh minh họa.

<details>
<summary>Xem màn hình ghép trên hai máy</summary>

| Trên điện thoại | Trên PC |
| --- | --- |
| <img src="docs/preview/android-pair.png" width="230" alt="Android hiện QR và sáu số dùng để ghép máy"> | <img src="docs/preview/windows-pair.png" width="580" alt="Windows nhập mã ghép đang hiện trên điện thoại"> |

</details>

## Kết nối khi ở xa

### Bật Internet trên PC

1. **Giữ điện thoại kết nối qua USB hoặc mạng nội bộ.** Mở **Tổng quan → Đường truyền → Dùng Internet** trong Umi Link trên PC.
2. Chọn đúng tên điện thoại có trạng thái **Wi-Fi** hoặc **USB**. Bấm **Bật Internet cho máy này**. Trên máy mới, giữ mặc định **Địa chỉ nhanh** và **Tự tìm địa chỉ mới**.
3. Chờ lần lượt **Đã lưu khóa trên điện thoại** và **Đường truyền đã xác minh**. Máy mới sẽ tải và kiểm tra chương trình Cloudflare Tunnel. Tên miền mới có thể mất vài phút để hoạt động. Hãy giữ kết nối ban đầu đến khi xong.

| Khi điện thoại còn kết nối tại chỗ | Khi đã có thể thử từ mạng khác |
| --- | --- |
| ![Chọn điện thoại đang ở gần rồi bấm Bật Internet cho máy này](docs/preview/windows-remote-guide.png) | ![Điện thoại đã lưu khóa, đường truyền đã xác minh và địa chỉ mã hóa đã đồng bộ](docs/preview/windows-remote-ready.png) |

### Thử bằng 4G/5G trước khi đi

1. Trên Android, mở **Kết nối**. Nếu đang ở trong chat, mở thanh bên rồi chạm **tên PC** ở dưới cùng. Trong **Đường truyền**, chọn **Internet**.
2. Rút cáp USB dữ liệu, bật dữ liệu di động rồi tắt Wi-Fi **trên điện thoại**. Giữ kết nối mạng của PC. Bạn cũng có thể thử bằng Wi-Fi khác.
3. Kiểm tra đúng tên PC, thấy chữ **Internet** và bấm **Đo tốc độ**. Khi có kết quả trên đường Internet, mở lại một hội thoại. Nếu dùng nhiều PC, chọn **Đổi PC** rồi chọn đúng máy đã cấp quyền.
4. Có thể chuyển về **Tự động**. Ứng dụng ưu tiên USB, sau đó Wi-Fi và cuối cùng Internet. Để PC thức, cho Umi Link [thu nhỏ xuống khay](docs/HUONG-DAN.md#umi-link-chạy-nền-trên-windows). Sau khi khởi động lại Windows, hãy đăng nhập và mở lại Umi Link.

| Chọn Internet trên Android | Kiểm tra quyền trên Windows |
| --- | --- |
| <img src="docs/preview/android-connection.png" width="235" alt="Điện thoại đang dùng Internet và có nút Đo tốc độ"> | <img src="docs/preview/windows-devices.png" width="610" alt="Quản lý Internet và từng quyền của điện thoại trong Thiết bị"> |

**Địa chỉ nhanh** dùng [Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/). Bạn không cần tài khoản Cloudflare, tên miền, VPS, IP tĩnh hoặc chuyển tiếp cổng trên router. Đây là dịch vụ thử nghiệm, địa chỉ có thể thay đổi và thời gian hoạt động không được bảo đảm. Khi bật tự tìm, Umi Link gửi địa chỉ đã mã hóa qua ntfy.sh để điện thoại tìm lại PC. [Cách dùng tên miền riêng](docs/HUONG-DAN.md#tên-miền-riêng) · [Dữ liệu đi qua đâu](SECURITY.md#khi-bật-internet)

### Chọn đúng quyền cho điện thoại

- **Internet** cho phép điện thoại đã ghép kết nối từ xa. Chỉ quyền này là đủ để kiểm tra kết nối. Muốn ngắt riêng đường từ xa, tắt **Thiết bị → Internet** dưới điện thoại đó. Nếu mất điện thoại, chọn **Hủy ghép**.
- **Toàn quyền Codex** cho phép thao tác trực tiếp với chat trên PC. Chỉ bật ở **Thiết bị** cho điện thoại bạn tin cậy. Quyền này có thể cho phép thực hiện lệnh và sửa tệp ngoài thư mục đã chia sẻ, tùy quyền của phiên Codex trên PC.
- **Ưu tiên Codex Desktop** nằm trong **Tổng quan** trên PC. Bật nếu bạn muốn gửi từ điện thoại rồi dùng ngay chat đó trong Codex Desktop. Trên điện thoại chọn **Trên PC**. Nếu thấy **Đang mở trong ứng dụng khác**, xem [cách trả chat về PC](docs/HUONG-DAN.md#chuyển-chat-về-codex-pc).
- **Nguồn PC**, **Âm thanh PC** và **Chụp màn hình PC** là quyền riêng. Bạn có thể để tắt khi chỉ cần chat. Tắt máy hoặc cho PC ngủ sẽ ngắt kết nối, không thể dùng chính đường hầm đó để đánh thức PC.

### Nếu chưa kết nối được

| Bạn thấy gì? | Việc cần kiểm tra |
| --- | --- |
| PC chưa tìm thấy Codex | Mở Codex trên PC bằng đúng hồ sơ Windows, đăng nhập rồi chọn **Cài đặt → Codex trên máy tính → Kết nối lại**. |
| Không thấy điện thoại hoặc nút bật Internet chưa dùng được | Kiểm tra kết nối trực tiếp, vào đúng PC và xác nhận ghép trên hai máy. Nếu đã tạm tắt quyền trên Android, mở **Cài đặt → Quyền trên PC** để bật lại. |
| Còn chờ đăng ký khóa | Kết nối lại bằng USB hoặc Wi-Fi nội bộ, cập nhật cả hai ứng dụng và giữ Umi Link mở trên điện thoại. Không thể ghép máy lần đầu chỉ bằng Internet. |
| PC chờ tên miền hoặc đang thử lại | Kiểm tra PC có vào được GitHub và Cloudflare. Đừng bấm tạo lại nhiều lần. Trên mạng có quản trị, nhờ kiểm tra [kết nối đi ra TCP 7844](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/configure-tunnels/tunnel-with-firewall/) cho HTTP/2. Không cần tắt tường lửa hoặc mở cổng vào. |
| Ở nhà dùng được, ra ngoài lại mất kết nối | Kiểm tra PC có thức, còn chạy Umi Link và đúng điện thoại được cấp Internet. Trên Android kiểm tra dữ liệu di động, chọn **Internet** rồi **Thử lại ngay**. Nếu không đồng bộ được địa chỉ mới, xem [cách nhập địa chỉ thủ công](docs/HUONG-DAN.md#khi-ở-xa). |

[Hướng dẫn chi tiết](docs/HUONG-DAN.md#truy-cập-qua-internet) · [Các quyền và cách thu hồi](SECURITY.md#dữ-liệu-và-quyền)

## Giao diện và tính năng

| Chat mới | Thanh bên | Đọc hội thoại |
| --- | --- | --- |
| ![Chat mới](docs/preview/android.png) | ![Thanh bên theo dự án](docs/preview/android-drawer.png) | ![Đọc hội thoại](docs/preview/android-reader.png) |

![Tổng quan Umi Link trên Windows](docs/preview/windows.png)

Ảnh minh họa dùng dữ liệu mẫu. Xem [cách kiểm thử](docs/KIEM-THU.md). Trên Android, cho phép thông báo nếu bạn muốn nhận câu hỏi hoặc biết khi Codex làm xong trong lúc dùng ứng dụng khác. Trong **Tổng quan** trên PC, bật **Câu hỏi từ Codex Desktop** để nhận thêm biểu mẫu đang mở trên Desktop.

## Từ điện thoại đến đúng PC

- **Chọn PC** bằng nút hai mũi tên trên thanh bên hoặc **Kết nối → Đổi PC**. Đặt tên riêng như Máy nhà và Văn phòng. Chọn Internet trên máy đã cấp quyền từ xa, Wi-Fi nếu đang cùng mạng, hoặc Tự động. Mỗi PC nhớ đường truyền riêng. Tại một thời điểm điện thoại điều khiển một PC.
- **Trạng thái máy** cho biết PC đang dùng và PC nào đã xác minh trực tuyến. Kiểm tra chạy trong bảng chọn máy. Nếu mạng tính phí, chạm **Kiểm tra Internet** để kiểm tra một lần.
- **Ghim trên điện thoại** bằng cách nhấn giữ chat. Mục **Đã ghim** tách theo PC. Mục **Ghim từ Codex** giữ các ghim đọc từ Desktop.
- **Dữ liệu di động** trong Cài đặt cho biết dung lượng ước tính dùng chung cho các PC. Chọn mức MB hoặc GB để cảnh báo ở 80% và tạm dừng trước khi hết ngân sách. Không cần quyền hệ thống mới.
- **Chat song song** trên Android cho phép làm việc khác ngay khi chat gốc vẫn bận hoặc còn câu hỏi. Chọn **Bổ sung** để tiếp tục trong cùng chat. Với lịch đã hẹn, Umi Link giữ đúng chat ban đầu.
- **Tự kết nối lại** khi đổi mạng. Nếu mất tín hiệu sau khi gửi, điện thoại kiểm tra kết quả với PC theo mã lần gửi. Ứng dụng không tự lặp lại nội dung.
- **Hẹn nhiều chat cùng giờ** từ điện thoại hoặc PC. Windows tự chuyển từng tin vào đúng chat và đánh thức chat rảnh dưới nền. Bạn có thể tiếp tục làm việc ở cửa sổ khác. [Xem cách hẹn gửi](docs/HUONG-DAN.md#hẹn-gửi).
- **Đổi cấu hình khi đang chạy** bằng cách chạm tên model phía trên hoặc kéo thanh suy luận bên cạnh ô nhập. Chạm ⚡ để bật Fast, ∞ để bật Liên tục. Thả tay để lưu, chạm ra ngoài để đóng. Mức hỗ trợ tùy mô hình và phiên Codex trên PC.
- **[Tác vụ nền](docs/HUONG-DAN.md#xóa-lưu-trữ-và-khôi-phục-dưới-nền)** xử lý tối đa 50 chat mỗi nhóm. Sau khi PC nhận việc, bạn có thể rời app. Xem tiến độ, dừng phần còn lại hoặc kiểm tra các mục chưa rõ. Xóa cần xác nhận, tác động đến chat gốc và có thể bao gồm cả chat con.
- **Ảnh và video** chỉ tải khi chạm. Xem video dưới 200 MB, tua hoặc xoay ngang. Bản xem tạm được giải phóng khi đóng hoặc rời app. Trong **Cài đặt → Ảnh và video**, quyền tải qua mạng tính phí mặc định tắt riêng cho ảnh và video.
- **Hạn mức** hiển thị tổng Cockpit khi có dữ liệu. Chạm tổng để xem phần trăm, giờ hồi và thời gian còn lại của từng tài khoản cho cả 5 giờ và tuần. Nếu thiếu, app hỏi phiên Codex hiện tại và gắn nhãn **Cá nhân** khi nhận được hạn mức.

| Chọn PC | Ghim theo máy | Ngân sách hằng tháng |
| --- | --- | --- |
| ![Đã xác minh PC trên Wi-Fi khi dùng Internet](docs/preview/android-computers.png) | ![Chat ghim theo máy](docs/preview/android-pins.png) | ![Ngân sách di động](docs/preview/android-budget.png) |

## Thiết lập điện thoại

- **Chỉ cần chat** — Cài APK, ghép qua Wi-Fi và dùng Codex. Không cần root, gỡ lỗi USB, Trợ năng, camera điện thoại, thông báo hay quyền đọc toàn bộ tệp. [Android](https://support.google.com/android/answer/9457058?hl=vi) vẫn yêu cầu xác nhận khi cài APK ngoài cửa hàng. Nếu thiết bị áp dụng [Tự động chặn của Samsung](https://www.samsung.com/vn/support/mobile-devices/protect-your-galaxy-device-with-the-new-auto-blocker-feature/), chính sách đó có thể chặn cài APK.
- **Muốn giữ kết nối** — Mở **Cài đặt → Quyền và kết nối nền**. Mục này cho biết tình trạng pin, thông báo và khóa ứng dụng, có lối vào phần tự khởi chạy trên các máy Xiaomi tương thích.
- **Quản lý dung lượng** — Chọn [Cài đặt → Bộ nhớ tạm](docs/HUONG-DAN.md#bộ-nhớ-android). Umi Link kiểm tra khi mở và mỗi 6 giờ trong phiên. Tệp tạm vượt 24 MB sẽ được dọn. Lịch sử chat nằm trên PC. Android 10 trở lên còn dọn được các APK cũ do bộ cập nhật của ứng dụng tạo.

| Tìm PC | Mã ghép trên Android | Quản lý quyền |
| --- | --- | --- |
| ![Tìm PC](docs/preview/android-connect.png) | ![Mã ghép mẫu đã vô hiệu](docs/preview/android-pair.png) | ![Quản lý quyền trên điện thoại](docs/preview/android-security.png) |

![Quét QR bằng PC](docs/preview/windows-qr.png)

## Codex và Yoga Book dùng USB cùng lúc

Umi Link nhận diện riêng điện thoại và Lenovo Yoga Book YB1-X90F. Cắm cả hai vào PC. Chọn **Tự động** trên điện thoại để ưu tiên USB. Nếu đang gửi tin hoặc trả lời câu hỏi, ứng dụng chờ xác nhận trên đường đang dùng trước khi tự đổi đường truyền. Trên Windows, **Mở hội thoại** đưa bạn đến Codex, còn **Cáp USB → …** cho biết thiết bị nào sẽ nhận APK.

Từ **Kết nối** trên điện thoại, bạn có thể kiểm tra Yoga Book hoặc cho máy ngủ sau khi xác thực. [Hướng dẫn liên kết Yoga Book](docs/HUONG-DAN.md#cho-yoga-book-ngủ-từ-xa).

![Kiểm tra Yoga Book qua điện thoại](docs/preview/android-yoga.png)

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

## Soạn tin và nhận kết quả trên điện thoại

Trong ô chat, gõ `/` hoặc `@`, hoặc chạm **+** để chọn bằng tay.

| Lệnh nhanh | Gợi ý từ PC | Mở kết quả |
| --- | --- | --- |
| ![Chọn lệnh sau khi gõ dấu gạch chéo](docs/preview/android-slash.png) | ![Chọn tệp, kỹ năng và ứng dụng từ PC](docs/preview/android-mentions.png) | ![Thông báo Codex đã làm xong với nút Xem](docs/preview/android-finished.png) |

| Bạn muốn | Cách làm |
| --- | --- |
| Đổi mô hình, hẹn gửi hoặc tìm trong chat | Gõ `/model`, `/schedule` hoặc `/find`, rồi chạm lệnh. Danh sách thay đổi theo quyền của bạn. |
| Lập kế hoạch hoặc rà soát thay đổi | Chọn `/plan` hoặc `/review`. Mục có nhãn **Mẫu** điền nội dung để bạn sửa trước khi nhấn gửi. |
| Chọn tệp, thư mục, kỹ năng hoặc ứng dụng | Gõ `@` rồi nhập một phần tên. Có thể mở thẳng từng nhóm bằng `/files`, `/skills` và `/apps`. |

Để dùng gợi ý từ PC, hãy cập nhật cả hai máy, chọn một dự án và chỉ cấp **Toàn quyền Codex** trong **Thiết bị** cho điện thoại bạn tin cậy. Tệp và thư mục được chèn bằng đường dẫn tương đối. Khi gửi, PC kiểm tra lại kỹ năng, ứng dụng và tiện ích bạn chọn theo cấu hình Codex hiện tại.

**Để nhận báo khi xong**, vào **Cài đặt → Báo khi Codex làm xong** trên Android. Chọn **Cấp quyền thông báo** nếu Android đang chặn. Bật **Giữ kết nối nền** trong **Quyền và kết nối nền** để nhận khi chuyển ứng dụng. Chạm thông báo hoặc chọn **Xem** trong Umi Link để mở đúng chat. Khi đóng hẳn ứng dụng hoặc ngắt kết nối với PC, điện thoại có thể bỏ lỡ kết quả.

## Cập nhật

Windows và Android tự kiểm tra khi khởi động ứng dụng rồi kiểm tra lại **mỗi 2 giờ** khi ứng dụng đang chạy. Lựa chọn tắt tự kiểm tra trước đây được giữ nguyên. Mở **Tổng quan → Cập nhật** trên PC hoặc **Cài đặt → Cập nhật ứng dụng** trên Android để đổi tùy chọn, kiểm tra ngay hoặc tải bản mới. Bạn có thể chọn **Để sau** hoặc **Bỏ qua bản này**. Lần kiểm tra thủ công vẫn cho tải bản đã bỏ qua.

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
| Đọc lệnh, thời gian và kết quả | Bấm dòng lệnh trong chat. Mở nhóm hoạt động nếu có nhiều lệnh |
| Chọn ảnh, nhập bằng giọng nói | Nút **+** hoặc mic nếu Android có trình nhận giọng nói |
| Chỉnh cỡ chữ, tìm tin đã tải, ẩn hoặc hiện lệnh | Nút **⋯** trong chat |
| Xem tổng 5 giờ, tuần và tok/s | Chạm thanh **Tổng nhóm** |
| Trả lời Codex | Chạm thẻ phía trên ô nhập, **Cần phản hồi** ở thanh bên hoặc thông báo Android. Chọn đáp án hoặc tự viết rồi bấm **Gửi trả lời** |
| Bật hoặc tắt thông báo câu hỏi | Thanh bên → **Cài đặt → Báo khi cần phản hồi** |
| Chuyển USB, Wi-Fi và Internet | Mở thanh bên → tên PC ở dưới cùng → **Đường truyền** |
| Ngừng cho phép | Tắt từng quyền, tạm dừng kết nối hoặc hủy ghép trong **Thiết bị** trên Windows |

| Câu hỏi trong chat | Chọn hoặc gõ đáp án | Liên tục và Fast |
| --- | --- | --- |
| ![Câu hỏi trong chat](docs/preview/android-request.png) | ![Trả lời Codex](docs/preview/android-reply.png) | ![Mức suy luận](docs/preview/android-modes.png) |

| Hẹn gửi | Hoạt động trong chat | Chi tiết lệnh |
| --- | --- | --- |
| ![Hẹn gửi vào cuộc trò chuyện](docs/preview/android-schedule.png) | ![Hoạt động](docs/preview/android-activity.png) | ![Kết quả lệnh](docs/preview/android-command.png) |

[Hướng dẫn đầy đủ và cách xử lý lỗi](docs/HUONG-DAN.md) · [Kết quả kiểm thử](docs/KIEM-THU.md) · [Thay đổi](CHANGELOG.md) · [Thành phần sử dụng](THIRD-PARTY.md)

## Giới hạn cần biết

- Để dùng đồng bộ nhanh, cập nhật cả hai máy lên 1.6.0 hoặc mới hơn. Ứng dụng theo dõi thay đổi nội dung của chat đang mở và dấu hiệu lượt chạy trong danh sách. Khi đổi mạng hoặc thiếu dữ liệu, ứng dụng kiểm tra lại lịch sử trên PC.
- [Dùng chung chat](docs/HUONG-DAN.md#tiếp-tục-chat-đang-có-trên-pc) cần Codex Desktop hỗ trợ hàng đợi. Để tự chuyển hướng vào lượt Desktop, PC cần hiện đúng chat ở trước cùng. Bạn có thể xác nhận riêng trên điện thoại khi cửa sổ Codex đang ở phía sau nhưng vẫn hiện đúng nút. Tin nhắn thường không trả lời hay bỏ qua biểu mẫu. [Xem cách trả lời câu hỏi](docs/HUONG-DAN.md#nguồn-câu-hỏi). Quyền chạy lệnh do phiên Desktop quyết định.
- [Hẹn gửi](docs/HUONG-DAN.md#hẹn-gửi) cần PC thức và Umi Link đang chạy. Từ bản Windows 1.10.1, bạn không cần mở từng chat rảnh khi đến giờ. Nếu Desktop đang bận và không thể chuyển hướng, tin vẫn chờ đến lượt. Khi mở lại Umi Link sau giờ hẹn, tin chưa chuyển được đánh dấu **Lỡ hẹn**. Khi Codex xác nhận đã nhận tin, lịch tự biến mất trên cả PC và điện thoại.
- Android có công tắc riêng cho câu hỏi và lượt Codex hoàn tất. Thông báo hoàn tất không chứa nội dung chat, tên dự án hay đường dẫn. Với thao tác xóa có thể chọn riêng **Báo khi xong**. Dòng trạng thái kết nối nền có nút **Ngắt kết nối**.
- Điện thoại và PC xác thực chứng chỉ của nhau qua TLS. Khi bật Internet, lớp TLS bên trong đi qua kết nối WebSocket bảo mật và Cloudflare Tunnel. Nếu bật tự tìm, ntfy.sh nhận một bản tin mã hóa chứa địa chỉ cùng mốc thời gian. Các dịch vụ trung gian vẫn có thể thấy thông tin kết nối như địa chỉ IP và thời điểm kết nối. Việc gửi yêu cầu, ảnh và sử dụng công cụ của Codex vẫn theo tài khoản, nhà cung cấp và thiết lập trên PC. Trình nhận giọng nói do Android cung cấp có thể dùng mạng.
- Chỉ ghép máy mình tin cậy. Ở chế độ cơ bản, lượt do Umi Link xử lý tuân theo quyền thư mục. Khi cấp Toàn quyền Codex, hãy kiểm tra riêng quyền của phiên Desktop.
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

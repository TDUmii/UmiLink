# Hướng dẫn sử dụng Umi Link

## Cài đặt và ghép thiết bị

Nếu đây là PC mới, bắt đầu với [hướng dẫn cài bằng tài khoản của bạn](../README.md#tải-umi-link). Để dùng mạng di động, xem [cách bật Internet và thử bằng 4G/5G](../README.md#kết-nối-khi-ở-xa). Hai máy phải ghép lần đầu bằng Wi-Fi nội bộ hoặc USB.

Tải [bộ cài Windows x64](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink-Setup-x64.exe) và [APK Android](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink.apk). Xem [cách kiểm tra bản phát hành](../SECURITY.md#cập-nhật).

Mở **UmiLink-Setup-x64.exe** bằng tài khoản Windows đang dùng Codex. Chọn nơi cài và lối tắt. Nếu đang dùng bản ZIP, thoát Umi Link ở khay hệ thống rồi chọn đúng thư mục chứa **UmiLink.exe** để giữ một bản. Bộ cài không yêu cầu quyền quản trị. Gỡ trong **Cài đặt Windows → Ứng dụng → Ứng dụng đã cài đặt** giữ dữ liệu ghép đôi của người dùng.

Umi Link ưu tiên Codex đi kèm ChatGPT trong gói Windows đã đăng ký. Nếu không thấy, ứng dụng tìm bản Codex cài riêng. Mở **Codex** trong ChatGPT, đăng nhập rồi chọn **Cài đặt → Codex trên máy tính → Kết nối lại**. Khi kết nối thành công, dòng này hiển thị nguồn và số mô hình.

### Điện thoại mới chưa cài ứng dụng

1. Trên PC, chọn **Tổng quan** hoặc **Thiết bị** rồi bấm **Tải app Android**.
2. Mở camera trên điện thoại, quét mã và mở liên kết GitHub. Nếu camera không đọc QR, bấm **Sao chép link** trên PC. Điện thoại cần Internet để tải tệp, có thể dùng mạng di động.
3. Mở **UmiLink.apk** trong mục Tải xuống và xác nhận cài đặt trên Android. Sau khi cài xong, chọn **Bắt đầu ghép** trên PC. Nếu PC đang tạm dừng, hãy tiếp tục kết nối khi bạn sẵn sàng ghép.

![Mã tải APK trong Umi Link trên PC](preview/windows-android.png)

Mã tải trên PC chỉ chứa liên kết công khai đến bản Android mới nhất. Để kết nối, dùng mã ghép riêng do ứng dụng trên điện thoại tạo và xác nhận ở cả hai máy.

### Chỉ dùng Wi-Fi, không cần quyền nâng cao

1. Cho điện thoại và PC vào cùng mạng nội bộ. PC có thể cắm dây Ethernet vào bộ định tuyến Wi-Fi.
2. Trên Windows, bấm **Ghép thiết bị**. Trên Android, mở **Kết nối → Mã ghép và QR**. Mã trên điện thoại tồn tại 2 phút, cửa sổ nhận ghép của PC mở tối đa 3 phút.
3. Trên PC, dùng **Nhập mã** để nhập 6 số, hoặc **Quét QR → Bật camera** rồi hướng màn hình điện thoại về phía camera. Nếu PC không có camera, có thể dùng **Chọn ảnh QR**. Hạn chế đưa ảnh mã qua dịch vụ lưu trữ bên ngoài.
4. So sánh mã kiểm tra 8 ký tự trên PC với mã ở điện thoại. Nếu khớp, bấm **Khớp mã, cho phép** ở PC và **Hai mã trùng nhau** ở Android. Bạn có thể xác nhận ở bên nào trước cũng được. Hủy nếu mã khác hoặc bạn không vừa yêu cầu ghép.
5. Nếu bộ định tuyến chặn tìm kiếm tự động, thử QR hoặc **Kết nối bằng IP** trên điện thoại và **Dùng IP** trên PC. Nhập IP điện thoại. Cách này vẫn cần hai máy liên lạc được qua mạng nội bộ.

![Nhập mã trên Windows](preview/windows-pair.png)

Các máy Samsung, Xiaomi và Android thông thường đều có thể chat, mở lịch sử đã chia sẻ, gửi câu trả lời và chọn chế độ Codex mà không cần root, Trợ năng hay gỡ lỗi USB. Việc cài APK ngoài cửa hàng tuân theo chính sách của Android và nhà sản xuất. Umi Link không yêu cầu quyền tự cài ứng dụng khác.

### Bộ nhớ Android

Vào **Cài đặt → Bộ nhớ tạm** để đo dung lượng. Chọn **Dọn bộ nhớ tạm** nếu muốn dọn ngay. Dọn xong, ứng dụng đo lại và cho biết đã giải phóng bao nhiêu. Việc dọn không làm mất ghép nối, khóa, cài đặt, bản nháp đang mở hay ảnh gốc.

- **Tệp tạm trên điện thoại** là phần Umi Link có thể tự quản lý. Ứng dụng kiểm tra khi mở, khi trở lại sau thời gian dài và mỗi 6 giờ trong phiên. Khi vượt 24 MB, ứng dụng yêu cầu WebView dọn cache và xóa tệp tạm có thể tạo lại. Tệp cập nhật đang tải được giữ riêng. Tệp tải dở của phiên cũ được dọn cả khi chưa đến ngưỡng.
- **Tổng dung lượng ứng dụng** do Android báo, gồm mã ứng dụng, dữ liệu và bộ nhớ đệm. Mốc 24 MB chỉ dùng để dọn tệp tạm. Phần do hệ điều hành quản lý có thể được tạo lại. Nếu máy không cung cấp số tổng, bạn vẫn xem và dọn được tệp tạm.
- **Hội thoại** được đọc từ PC khi cần. Trên Android, bản nháp văn bản chỉ ở trong RAM. Có thể giữ 32 bản nháp ngoài ô đang soạn. Khi hết chỗ, ứng dụng nhắc bạn xử lý bản nháp trước khi chuyển sang cuộc trò chuyện trống. Hãy gửi hoặc sao chép nội dung quan trọng trước khi thoát hẳn ứng dụng hoặc cài bản mới.
- **Tệp APK** do Umi Link lưu vào Tải xuống trên Android 10 trở lên được kiểm tra theo ứng dụng tạo, thư mục, loại tệp và phiên bản. Bản cũ được dọn sau khi cài phiên bản mới hoặc lưu thành công APK mới. Bản trùng của cùng phiên bản chỉ được dọn khi đã lưu bản thay thế. Tệp tải bằng trình duyệt, tệp đổi tên tùy ý và tệp tự chọn nơi lưu trên Android 8–9 do bạn quản lý.

![Bộ nhớ tạm với số liệu minh họa](preview/android-storage.png)

### Quyền và kết nối nền

Mở **Cài đặt → Quyền và kết nối nền**. Các tính năng bổ sung có thể bật riêng.

| Tùy chọn | Khi nào cần |
| --- | --- |
| Giữ kết nối nền | Muốn chờ câu hỏi hoặc kết quả khi chuyển sang ứng dụng khác. Cần quyền thông báo để hiện trạng thái kết nối im lặng. Hệ thống vẫn có thể thu hồi tiến trình. |
| Pin, Tự khởi chạy Xiaomi | Dùng khi thiết bị thường xuyên ngắt kết nối nền. Ứng dụng chỉ mở trang cài đặt. Vị trí có thể khác giữa các phiên bản Android. |
| Khóa Umi Link | Mở lại bằng xác thực hệ thống khi rời ứng dụng. Chặn ảnh chụp và nội dung đa nhiệm của Umi Link. Cần thiết lập khóa màn hình trước. |

### Quyền trên PC

Khi đã kết nối, vào **Cài đặt → Quyền trên PC** trên Android hoặc chạm tên PC trong thanh bên rồi chọn **Quyền trên PC**. Kiểm tra tên máy trước khi thay đổi.

| Quyền | Ảnh hưởng khi tạm tắt |
| --- | --- |
| Toàn quyền Codex | Quay về chế độ chat cơ bản. Lịch hẹn và tác vụ quản lý chat có thể dừng. |
| Âm thanh PC | Dừng gửi lệnh loa, mic và nhận tên bài đang phát. Giữ nguyên trạng thái Windows. |
| Chụp màn hình PC | Ngừng yêu cầu chụp từ điện thoại này. Ảnh đã lưu trên Windows được giữ nguyên. |
| Nguồn PC | Hủy thao tác nguồn đang chờ của điện thoại. |
| Internet | Ngắt đường từ xa sau khi xác nhận. Bật lại qua USB hoặc Wi-Fi nội bộ. |

Điện thoại có thể bật lại quyền đã được PC cấp và đang tạm tắt. Với quyền mới hoặc đã bị thu hồi, chạm **Yêu cầu** rồi mở Umi Link từ khay hệ thống Windows để kiểm tra và duyệt trong 90 giây. Không có phản hồi thì yêu cầu hết hạn. Muốn thu hồi hẳn, mở **Thiết bị** trên Windows.

### Chọn lệnh và nhắc đến tệp, kỹ năng hoặc ứng dụng

1. Mở dự án và đặt con trỏ ở vị trí cần chèn. Gõ `/` hoặc `@` sau khoảng trắng. Trên điện thoại, nút **+** cũng có **Lệnh nhanh** và **Nhắc đến bằng @**.
2. Gõ vài chữ để lọc rồi chạm một dòng. Nếu dùng bàn phím, di chuyển bằng ↑ hoặc ↓, chọn bằng Enter hoặc Tab và đóng bằng Escape. Lệnh như `/model` mở bảng điều khiển. Các mục **Mẫu** như `/plan`, `/review`, `/test` và `/explain` chèn yêu cầu để bạn chỉnh sửa trước khi gửi.
3. Với `@`, chọn **Tất cả**, **Tệp**, **Kỹ năng** hoặc **Ứng dụng**. Dùng `/files`, `/skills` hoặc `/apps` để mở ngay một nhóm. Gõ tên tệp hoặc một phần đường dẫn để phân biệt các tệp cùng tên. Ví dụ, chọn `@"docs/Ghi chú.md"` rồi viết tiếp nội dung cần xử lý.
4. Khi gửi tin, PC kiểm tra lại các kỹ năng, ứng dụng và tiện ích Codex đã chọn. Mỗi tin có thể chọn tối đa 8 mục loại này. Xóa tên đã chèn nếu muốn bỏ lựa chọn. Khi danh sách thay đổi, dùng nút **Tải lại gợi ý**.

Gợi ý từ PC yêu cầu cả hai máy dùng bản 1.17.0 trở lên và điện thoại có **Toàn quyền Codex**. Chỉ cấp quyền này cho thiết bị tin cậy. Danh sách tệp giới hạn trong dự án và bỏ qua một số thư mục ẩn, thư mục dựng ứng dụng, tệp khóa và liên kết. Mỗi nhóm hiện tối đa 40 kết quả cho một lần tìm. Tệp và thư mục được chèn dưới dạng đường dẫn tương đối. Danh sách ứng dụng phụ thuộc tài khoản và cấu hình Codex trên PC.

### Cập nhật phiên bản

Trong **Tổng quan** trên Windows chọn **Cập nhật**, hoặc vào **Cài đặt → Cập nhật ứng dụng** trên Android. Chọn **Kiểm tra bản mới** để kiểm tra ngay. **Tự kiểm tra bản mới** bật sẵn khi cài mới và giữ lựa chọn cũ khi nâng cấp. Mỗi lần khởi động lại ứng dụng sẽ kiểm tra một lần, sau đó kiểm tra theo chu kỳ 2 giờ trong lúc ứng dụng chạy. Đưa ứng dụng từ nền ra trước không làm kiểm tra lặp lại. Khi có bản mới, Windows hiện một thanh thông báo hoặc thông báo khay hệ thống. Android có thể báo bên ngoài ứng dụng khi được cấp quyền. Nếu bạn thoát hẳn, lần kiểm tra tiếp theo diễn ra khi mở lại.

- **Windows** — Nhấn **Tải bản cập nhật**, đợi kiểm tra tệp và bấm **Cài và mở lại**. Đợi tác vụ và thao tác nguồn kết thúc trước khi cài. Nếu nút cài được thay bằng **Xem yêu cầu**, chạm để mở đúng câu hỏi cần trả lời. Khi đang chạy tác vụ hoặc chờ lệnh nguồn, bảng cập nhật cũng có nút đưa đến mục tương ứng. Umi Link không tự trả lời hay dừng thay bạn. Nếu thư mục không cho phép ghi, thoát Umi Link rồi dùng bộ cài tại thư mục bạn có quyền ghi.
- **Để sau** đóng lời nhắc lần này. **Bỏ qua bản này** tắt thông báo riêng cho phiên bản đó. Khi có bản tiếp theo, ứng dụng vẫn báo nếu bật tự kiểm tra. Muốn tải lại bản đã bỏ qua, mở **Cập nhật**, chọn **Kiểm tra bản mới** nếu cần, rồi chọn **Tải bản cập nhật** hoặc **Nhận lại thông báo**.
- **Android** — Bấm **Tải APK đã ký**. Mở tệp trong **Tải xuống** và chọn **Cập nhật**. Android 8 và 9 có thể hỏi nơi lưu. Khi gặp lỗi chữ ký, hãy dừng lại, kiểm tra nguồn cài và tránh gỡ ứng dụng đang dùng vì gỡ sẽ mất danh tính ghép.
- **Lần nâng cấp từ 1.3** — Cài bản mới ở cả hai đầu rồi kết nối USB hoặc Wi-Fi một lần. Điện thoại đã được cấp Internet sẽ nhận khóa mới qua kết nối này. Không cần xóa cặp máy cũ.
## Chọn máy nhà hoặc máy ở chỗ làm

1. Ghép từng PC một lần bằng cáp hoặc khi điện thoại ở cùng mạng với PC. Muốn dùng máy nhà từ xa, cấp Internet cho điện thoại này trên máy nhà và chờ đồng bộ địa chỉ.
2. Mở thanh bên rồi nhấn nút **Đổi máy tính** có hai mũi tên. Bạn cũng có thể chọn **Kết nối → Đổi PC** hoặc **Chọn máy tính** khi ứng dụng đang nối lại.
3. Dùng biểu tượng bút chì để đặt tên riêng. Chọn **Internet** dưới Máy nhà hoặc **Wi-Fi** dưới Văn phòng. Khi chọn **Tự động**, ứng dụng ưu tiên USB, Wi-Fi rồi mới đến Internet của chính PC đó. Nút Internet chỉ xuất hiện với PC đã có thông tin kết nối từ xa.
4. Nút làm mới quét PC ở gần ngay cả khi bạn đang kết nối Internet. Chọn một PC mới và so mã hai phía. **Ghép PC khác** đưa về màn hình ghép qua mã, QR hoặc IP.

Mỗi lúc bạn điều khiển một PC. Chuyển máy sẽ đóng đường truyền cũ. Tác vụ và lịch gửi ở máy cũ vẫn chạy nếu PC đó còn hoạt động. Thông báo chỉ đến từ PC đang kết nối. Bản nháp văn bản được giữ riêng trong bộ nhớ khi chuyển PC. Ảnh đang xem sẽ đóng. Hãy gửi hoặc bỏ ảnh đính kèm trước khi đổi máy.

![Hai PC với hai đường truyền](preview/android-computers.png)

### Xem máy nào đang trực tuyến

Mở **Chọn máy tính**. Trạng thái phản ánh lần kiểm tra gần nhất trong bảng này. Để kiểm tra nhanh, nhấn nút làm mới.

| Trạng thái | Ý nghĩa |
| --- | --- |
| Đang dùng | Điện thoại đã kết nối để điều khiển PC này |
| Trực tuyến | Đã xác minh được PC qua đường truyền hiển thị mà vẫn giữ phiên đang dùng |
| Ở gần · Chưa xác minh | Có tín hiệu Wi-Fi, chưa xác nhận được danh tính hoặc quyền trên PC |
| Kiểm tra Internet | Mạng có thể tính phí. Chạm tên máy rồi xác nhận để kiểm tra đúng một lần |
| Tạm dừng mạng tính phí | Dùng USB, đổi sang Wi-Fi không tính phí hoặc chỉnh ngân sách |
| Chưa liên lạc được | Kiểm tra Umi Link ở PC, quyền Internet và kết nối mạng. Máy có thể vẫn đang bật |

Để xác minh qua Internet và Wi-Fi, cập nhật Umi Link trên cả PC và điện thoại lên 1.7.0 hoặc mới hơn. Khi PC vừa tạo địa chỉ Internet, có thể cần chờ hệ thống tên miền cập nhật. Chỉ máy đang dùng mới gửi nội dung và câu hỏi sang điện thoại. Đóng bảng chọn máy để ngừng kiểm tra các PC khác.

### Ghim hội thoại theo PC

1. Vuốt từ trái sang phải để mở thanh bên. Nhấn giữ một chat trong **Dự án** hoặc **Gần đây** rồi chọn **Ghim trên điện thoại**. Chế độ cơ bản cũng ghim được.
2. Mở **Dự án → Đã ghim** để xem các chat của PC đang chọn. Chat vẫn nằm trong thư mục gốc. Nhấn giữ và chọn **Bỏ ghim** để gỡ khỏi mục này. Mục **Ghim từ Codex** hiển thị ghim gốc trên PC, không lặp lại chat đã ghim tại đây.
3. Khi có quyền quản lý hội thoại, **Chọn nhiều** cho phép ghim một lần tối đa 50 chat. Mỗi PC có tối đa 100 ghim riêng trên thiết bị. Nếu tất cả chat được chọn đều đã ghim, nút đổi thành **Bỏ ghim**.
4. Ghim không thay đổi dữ liệu của Codex Desktop. Khi nhận xác nhận lưu trữ hoặc xóa, Umi Link bỏ ghim tương ứng. **Quên máy** xóa ghim thuộc PC đó trên điện thoại. Chỉ những chat PC đang chia sẻ mới có thể xuất hiện.

![Ghim trên điện thoại](preview/android-pins.png)

## Bắt đầu từ màn hình chat

Mở Umi Link trên PC rồi mở ứng dụng trên Android. Sau khi ghép, điện thoại ghi nhớ máy tính. Chế độ **Tự động** ưu tiên USB, sau đó đến Wi-Fi cùng mạng, rồi tới Internet nếu đã cấp quyền. Không cần cắm cáp khi dùng Wi-Fi hoặc Internet. Chạm tên máy tính ở cuối thanh bên để chọn đường truyền hoặc đo độ trễ.

Khi PC có thêm đường truyền ưu tiên, ứng dụng giữ kết nối đang dùng trong lúc chờ xác nhận tin gửi hoặc câu trả lời. Nếu mất hẳn kết nối, hãy kiểm tra hội thoại và hàng đợi trước khi gửi lại. Khi đổi đường truyền, ô Yoga Book đọc trạng thái từ kết nối mới. Lệnh cho ngủ không được gửi lại tự động.

Trên điện thoại, bạn sẽ thấy tên **Codex**, thanh hạn mức và ô **Nhắn cho Codex** dưới cùng. Chạm tên thư mục giữa màn hình để đổi dự án trước khi gửi. Dòng **Chỉ đọc tệp** nghĩa là lượt chạy qua Umi Link đang dùng sandbox chỉ đọc. Bạn vẫn có thể hỏi, đọc câu trả lời và yêu cầu Codex phân tích.

- **Nút hai gạch** mở thanh bên. Bạn cũng có thể vuốt từ trái sang phải ngay giữa khu vực đọc chat. Ô nhập, vùng chọn chữ, bảng và khối mã giữ thao tác riêng. Vuốt ngược lại, chạm vùng tối, nút đóng hoặc nút Back của Android để đóng.
- **Bảng và khối mã** cho phép vuốt dọc ngay trên nội dung để cuộn cả cuộc chat. Kéo ngang trong bảng để đọc các cột phía sau. Trong các bảng tùy chọn, kéo phần nội dung lên xuống để xem các thiết lập bên dưới.
- **Dự án** nhóm chat theo gán dự án của Codex. Khi chưa có gán tường minh, Umi Link chọn thư mục gốc gần nhất. Các dự án trống nằm dưới mục có thể mở rộng. Bấm **+** cạnh một dự án để tạo chat tại đó.
- **Gần đây** sắp xếp theo cập nhật mới nhất. **Lưu trữ** đọc lịch sử đã lưu trữ, kể cả các trang tiếp theo. Chat ghim và nhóm tùy chỉnh hiện khi có dữ liệu.
- Ô tìm kiếm chấp nhận từ khóa tiếng Việt có dấu hoặc không dấu. Khi đang đọc, vào **⋯ → Tìm trong hội thoại** để chuyển giữa các tin đã tải bằng hai mũi tên. Bấm **Tải tin nhắn cũ hơn** nếu cần mở rộng phạm vi.
- Trong chat mới hoặc chế độ cơ bản, chạm **Codex** để chọn mô hình có sẵn trên PC. Chạm vào tên mức cạnh nút **+** để đổi mức suy luận. Trong lúc Codex làm việc, bạn có thể gửi bổ sung hoặc nhấn hình vuông để dừng tác vụ do Umi Link khởi chạy.
- Bấm **+ → Đính kèm ảnh** để chọn một ảnh. Ứng dụng tạo JPEG mới trên thiết bị, giảm cạnh dài xuống tối đa 1.680 px và giới hạn khoảng 750 KB. Hãy nhập thêm lời nhắn rồi nhấn gửi. Trên PC có thể dán ảnh vào ô soạn thảo.
- Nút mic, nếu có, mở trình nhận giọng nói của Android với tiếng Việt và ưu tiên xử lý ngoại tuyến. Kiểm tra bản nháp rồi nhấn gửi. Umi Link không tự ghi âm nền.
- **⋯** cho chọn một trong bốn cỡ chữ, bật chi tiết lệnh và tệp, tải lại hoặc chọn thư mục cho chat mới. Có thể sao chép tin nhắn và từng khối mã. Ảnh JPEG, PNG hoặc WebP nhỏ được lưu nội tuyến trong tin người dùng có thể mở lại theo yêu cầu. Tệp chỉ có đường dẫn cục bộ, ảnh lớn, giao diện plugin và kết quả đặc biệt cần xem ở cửa sổ thật.
- Nhấn tên máy tính ở cuối thanh bên để xem trạng thái đường truyền. Biểu tượng cài đặt bên cạnh cho phép đổi giao diện sáng/tối, bật thông báo câu hỏi và quản lý máy đã ghép.
- **Vòng tròn quay** cạnh tên chat báo hiệu một lượt đang làm việc. Nhấn giữ tên chat khoảng nửa giây để xem thao tác. Khi cần quản lý nhiều chat, chọn **Chọn nhiều**, chạm các chat kể cả khác dự án hoặc **Chọn tất cả** trong danh sách đang hiển thị, tối đa 50 chat.
- **Lưu trữ** chuyển chat vào kho. Trong **Lưu trữ**, nhấn giữ để **Khôi phục** hoặc **Xóa hội thoại**. Lệnh xóa tác động lên cả PC và điện thoại, không thể hoàn tác. Đọc lại danh sách tên trước khi xác nhận. PC sẽ từ chối các chat đang chạy, đang chờ gửi hoặc đã thay đổi. Điện thoại cần quyền **Toàn quyền Codex** do PC cấp.

## Xóa, lưu trữ và khôi phục dưới nền

1. Nhấn giữ tên chat, chọn **Chọn nhiều** và đánh dấu tối đa 50 mục. Bấm **Xóa**, đọc lại số lượng và cuộn danh sách tên. Xóa vĩnh viễn cũng có thể xóa hội thoại con. Có thể dùng **Lưu trữ** nếu còn muốn khôi phục sau này.
2. Khi xóa, tùy chọn **Báo khi xong** xuất hiện nếu Android đã có quyền thông báo và đang giữ kết nối nền. Tắt công tắc nếu chỉ cần xem trong ứng dụng. Mỗi nhóm xóa có một thông báo riêng, ẩn tên chat và nội dung trên màn hình khóa.
3. Sau khi xác nhận, bạn có thể tiếp tục dùng chat. Khi **PC đã nhận** hoặc đã hiện tiến độ, PC tự chạy kể cả khi điện thoại rời mạng. Để Umi Link mở trên PC. Nếu chưa có xác nhận, mở **Tác vụ nền** trước khi chọn lại.
4. Vuốt mở thanh bên, chạm dòng tiến độ hoặc **Tác vụ nền**. Có thể **Dừng phần còn lại** và xác nhận lần nữa. Phần đã xong và các lệnh Codex đang xử lý vẫn có hiệu lực.
5. Chạm thông báo hoặc xem kết quả để phân biệt số thành công, số cần xem và số chưa xử lý. **Kiểm tra lại kết quả** chỉ đọc trạng thái, không phát lại lệnh xóa. Nếu Windows bị tắt giữa chừng, mở lại PC và kết nối để đối chiếu các mục chưa rõ. Các mục còn lại không tự chạy tiếp.

## Xem ảnh và video

Umi Link đọc các liên kết ảnh và video trong tin nhắn để tạo thẻ tệp. Từ 1.11.0, ứng dụng ẩn thẻ nếu đường dẫn nằm ngoài phạm vi chia sẻ. Ở bản cũ, dòng **Ngoài thư mục được chia sẻ** cho biết PC đã chặn tham chiếu đó. Tên tệp có thể có sẵn trong văn bản của cuộc trò chuyện. Việc nhắc đến ảnh chụp trong **Screenshots** không tự chia sẻ thư mục hoặc chuyển ảnh đến điện thoại.

Trong chat, thẻ tệp hiển thị tên, loại và kích thước. Chạm vào thẻ để tải một tệp. Dùng hai ngón để phóng ảnh, kéo xem từng vùng hoặc chạm hai lần. Video có thanh tua và nút **Xoay ngang**. Ưu tiên MP4 với H.264 và AAC. Khả năng phát tùy bộ giải mã của máy.

- Giới hạn ảnh là 50 MB. Video phải nhỏ hơn 200.000.000 byte. Ứng dụng chỉ đọc tệp hợp lệ trong phạm vi PC cho phép và các tệp đính kèm hợp lệ của chat. Liên kết web bên ngoài không tự tải. Nếu chỉ thấy thẻ báo lỗi, kiểm tra tệp gốc còn trên PC và dự án được chia sẻ.
- **Cài đặt → Ảnh và video** có hai quyền riêng, mặc định tắt cho mạng di động, VPN, mạng tính phí hoặc chưa xác định. Khi bật quyền video, mỗi lần tải trên các mạng đó vẫn phải xác nhận kích thước. Chuyển mạng khi đang tải sẽ dừng lượt tải để bạn quyết định lại. Cáp USB trực tiếp không tiêu tốn dữ liệu di động cho tệp.
- Bản xem tạm được giải phóng khi đóng trình xem, chuyển PC, rời ứng dụng hoặc mất kết nối. Tệp gốc trên PC không bị xóa. Quyền này áp dụng cho ảnh và video trong chat. Tin nhắn và tải bản cập nhật vẫn dùng đường truyền riêng.

| Quản lý chat | Xem sản phẩm |
| --- | --- |
| ![Menu khi nhấn giữ](preview/android-manage.png) | ![Thẻ ảnh và video](preview/android-media.png) |


## Ngân sách dữ liệu di động

Mở **Cài đặt → Dữ liệu di động** kể cả khi PC không kết nối. Bật **Giới hạn theo tháng**, chọn mức nhanh hoặc nhập số MB hoặc GB, rồi bấm **Lưu giới hạn**. Ví dụ, 0,5 GB tương ứng 500 MB. Phạm vi từ 1 MB đến 100 GB. Mặc định chưa đặt giới hạn. Quyền tải ảnh và video trên mạng tính phí vẫn mặc định tắt.

![Giới hạn theo tháng](preview/android-budget.png)

- **Đã dùng** ước tính tổng lưu lượng của Umi Link gửi và nhận trên 4G/5G, VPN, mạng Android đánh dấu tính phí và mạng chưa xác định. Bao gồm hội thoại, ảnh và video, kiểm tra máy, đường hầm và tải cập nhật trong app. Tất cả PC dùng chung bộ đếm trên điện thoại. USB trực tiếp và Wi-Fi không tính phí không bị trừ.
- **Từ mức 80%**, ứng dụng hiện cảnh báo khi dùng đường truyền tính phí. Có thể ẩn cảnh báo sớm. Ứng dụng không phát thêm thông báo hệ thống. Khi gần hết, Umi Link ngắt phiên tính phí, giữ lại thông tin ghép máy và chờ đổi mạng, đổi mức hoặc sang tháng mới.
- **Tệp vượt ngân sách** bị từ chối trước khi yêu cầu truyền nếu đã biết kích thước. App chừa phần trống cho điều khiển và giao thức. Khi đổi mạng, app dừng tải tệp. Nếu đã có lệnh hẹn trên PC thì PC vẫn xử lý. Mở lại để xem biên nhận.
- **Đổi giới hạn** không xóa phần đã dùng. Để bỏ mức trần, tắt công tắc rồi chọn **Bỏ giới hạn**. Bộ đếm đặt lại ngày 1 hằng tháng theo giờ điện thoại, bắt đầu tính từ phiên bản hỗ trợ tính năng này.
- **Số liệu ước tính** dựa trên gói ứng dụng và phần bù giao thức. Phí nhà mạng, gói truyền lại, tệp đang nhận, lưu lượng của trình duyệt ngoài và cách tính của hệ điều hành có thể khác. Nếu cần trần cước chặt, đặt thêm giới hạn dữ liệu trong Android hoặc với nhà mạng.

## Liên tục và Fast

Từ Umi Link 1.9.0 trên cả hai máy, chạm mức suy luận cạnh ô nhập. Kéo thanh đến mức muốn dùng, sau đó **chạm ra ngoài** hoặc bấm **Quay lại** trên Android để đóng. Lựa chọn được lưu khi thả tay hoặc chạm nút. Nếu đóng ngay, ứng dụng gửi thay đổi cuối cùng trước khi đóng.

- **∞** bật **Persistent** (Liên tục). Chạm lại để quay về nấc vừa dùng trong bảng. Kéo nút ∞ sang trái để giảm mức.
- **⚡** bật hoặc tắt Fast. Nút tốc độ cạnh ô soạn có thêm **Ultrafast** nếu mô hình hỗ trợ. Fast và Ultra có thể tiêu hao hạn mức nhanh hơn.
- **Tên mô hình** giữa bảng mở danh sách. Mỗi mô hình có các mức và tốc độ riêng. Có thể mở danh sách khi PC đang xác nhận mức vừa chọn. Đợi xác nhận trước khi chọn mô hình khác.
- **Mũi tên tròn** khôi phục mức và tốc độ mặc định của mô hình. Các chấm sáng dừng khi bảng bị ẩn hoặc thiết bị yêu cầu giảm chuyển động.

![Thanh Ultra và Persistent trên Android](preview/android-modes.png)

Với chat mới, ứng dụng nhớ lựa chọn theo PC và mô hình. Với lượt do Umi Link khởi chạy, ứng dụng gửi yêu cầu vào đúng mã lượt đang chạy. Khi Codex xác nhận, thay đổi có hiệu lực từ bước kế tiếp. Bước đang xử lý có thể vẫn dùng cấu hình cũ.

Với chat do Codex Desktop giữ, cần **Toàn quyền Codex**, phiên Windows mở khóa và đúng chat đang hiện ở cửa sổ trước cùng. Umi Link đọc lại bộ chọn trên PC rồi mới báo đã đồng bộ. Codex quyết định thời điểm dùng cấu hình mới. Nếu cần xác nhận riêng trên Desktop, hãy đọc và quyết định trên PC. Nếu PC đang mở ứng dụng khác, hãy trở lại đúng chat trước khi thử lại. Bản nháp được giữ nguyên.

## Xem lệnh trong chat

Từ bản 1.14.0, Umi Link đã bỏ Terminal và điều khiển màn hình hai chiều. Kết quả công việc do Codex thực hiện vẫn xuất hiện trong hội thoại. Cập nhật cả Android và Windows để dùng cùng bộ tính năng.

- Khi Codex chạy lệnh, một dòng hoạt động hiện ngay tại vị trí tương ứng. Chạm dòng này để xem lệnh, đường dẫn làm việc, thời gian, mã thoát và đầu ra nếu Codex cung cấp. Hai nút sao chép chỉ đưa văn bản vào bộ nhớ tạm, không thực thi lại lệnh.
- Nhiều hoạt động liên tiếp được gom thành một dòng. Chạm để mở danh sách, cuộn tới hoạt động muốn đọc rồi chạm lần nữa. Có thể xem tên tệp thay đổi, công cụ và từ khóa tìm kiếm. Bước đang xử lý hiện khi Codex gửi tiến độ.
- Lệnh và kết quả được lấy qua kết nối đã ghép. Umi Link chỉ yêu cầu phần kết quả đầy đủ khi bạn bấm vào một lệnh. Với lệnh đang chạy, có thể cần đợi Codex lưu đầu ra hoặc bấm tải lại. Ứng dụng đã giới hạn độ dài và che một số chuỗi bí mật phổ biến. Đầu ra vẫn có thể chứa dữ liệu riêng tư.
- Để giảm chi tiết, vào **⋯ → Hiện lệnh và hoạt động**. Nếu tắt mục này, các lệnh đang chạy vẫn hiện. Dùng **Tải tin nhắn cũ hơn** để xem các đợt hoạt động trước.
- Tác vụ ở chế độ cơ bản nhận sự kiện trực tiếp. Với chat do Desktop xử lý, tốc độ hiển thị phụ thuộc lúc Codex ghi lịch sử trên PC. Một số nhãn trạng thái có thể chỉ hiện trong giao diện Codex.

## Xem tin mới khi đang đọc

Nếu đang ở cuối chat, bạn thấy các thay đổi mới ngay khi ứng dụng đồng bộ. Vuốt lên đọc phần trước, ứng dụng giữ vị trí của bạn và hiện **Xem cập nhật** khi lịch sử thay đổi. Chạm nút hoặc trở xuống cuối chat để xem. Dấu này chỉ xuất hiện trong chat. Điện thoại vẫn chỉ phát thông báo khi Codex cần bạn trả lời.

Umi Link chỉ theo dõi cuộc chat hiện tại. Khi mở thanh bên, chuyển sang ứng dụng khác hoặc ngắt kết nối, điện thoại ngừng theo dõi. Nếu tín hiệu bị bỏ lỡ, ứng dụng tự kiểm tra lại. Khi dữ liệu không còn khớp, ứng dụng tải lại trang tin mới nhất. Nâng cấp cả hai máy để dùng cơ chế này.

## Truy cập qua Internet

### Thiết lập một lần gần PC

1. Mở **Umi Link → Tổng quan → Đường truyền → Dùng Internet**. Nếu chưa cài Android, chọn **Tải app Android** trên PC và quét mã tải.
2. Ghép khi hai máy cùng mạng nội bộ. PC có thể dùng dây Ethernet và điện thoại dùng Wi-Fi. Trên điện thoại chọn **Mã ghép và QR**. Trên PC quét QR hoặc nhập 6 số. Chỉ đồng ý khi hai mã kiểm tra khớp nhau. Có thể dùng USB nếu đã cho phép gỡ lỗi.
3. Chọn đúng điện thoại đang kết nối cục bộ, bấm **Bật Internet cho máy này**. Nếu PC từng có thiết bị khác được cấp Internet, xem danh sách các thiết bị cũng sẽ được kích hoạt lại. Nếu không còn dùng, hãy tắt quyền ở **Thiết bị** trước.
4. Giữ kết nối đến khi thấy **Đã lưu khóa trên điện thoại**. Trên PC mới, ứng dụng tự tải chương trình đường hầm, kiểm tra SHA-256 và mở kết nối đi ra. Đợi **Đường truyền đã xác minh**. Khi DNS chưa cập nhật, vẫn có thể dùng USB hoặc Wi-Fi. Tránh bấm tạo lại liên tục vì địa chỉ mới cần được kiểm tra từ đầu.
5. Trên điện thoại, mở **Kết nối → Internet**. Kiểm tra đúng tên PC và chữ **Internet**, thử **Đo tốc độ**, rồi chuyển lại **Tự động**. Sau đó có thể rời mạng nội bộ. PC cần thức, có mạng và còn chạy Umi Link. Thu nhỏ xuống khay vẫn giữ kết nối. Thoát hẳn ứng dụng sẽ ngắt đường truyền.

| Chọn điện thoại khi còn ở gần | Chờ xác minh trước khi đi |
| --- | --- |
| ![Thiết lập từ xa trên máy mới](preview/windows-remote-guide.png) | ![Đường truyền đã xác minh](preview/windows-remote-ready.png) |

Dùng **Tùy chọn Internet** để xem địa chỉ, chọn tên miền riêng hoặc thay đổi việc tự tìm địa chỉ. Trên bản cài mới, địa chỉ nhanh và tự tìm địa chỉ mới đã được chọn sẵn. PC đã cấu hình sẽ giữ nguyên lựa chọn. Khi không dùng tự tìm, cần chuyển địa chỉ mới tới điện thoại sau khi khởi động lại.

| Tình trạng | Cách xử lý |
| --- | --- |
| Không thấy điện thoại | Mở ứng dụng Android, kiểm tra hai máy dùng chung mạng riêng. Nếu mạng khách cách ly thiết bị, chuyển sang mạng tin cậy hoặc dùng USB. |
| Chưa lưu được khóa | Kết nối tại chỗ, mở ứng dụng ở cả hai đầu. Nếu trước đó đã tạm tắt, bật lại Internet ở **Quyền trên PC** trên điện thoại. |
| Chưa tải được đường hầm | Kiểm tra kết nối Internet của PC và quyền truy cập GitHub. Không tải tệp thay thế từ trang lạ. |
| Mạng công ty chặn kết nối | Nhờ quản trị mạng kiểm tra [kết nối đi ra của Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/configure-tunnels/tunnel-with-firewall/). Chế độ nhanh dùng HTTP/2 qua TCP 7844. Giữ tường lửa hoạt động và không chuyển tiếp cổng từ Internet vào PC. |
| Đã xác minh nhưng chưa đồng bộ được địa chỉ | Kiểm tra cảnh báo, giữ kết nối cục bộ để nhận địa chỉ hoặc nhập tên miền thủ công trên điện thoại. Thử chuyển hẳn sang Internet để xác nhận. |

![Tùy chọn Internet](preview/windows-internet.png)

### Khi ở xa

- Giữ PC đang bật và có mạng. **X** thu cửa sổ xuống khay nếu bật **Thu nhỏ xuống khay hệ thống**. **Thoát ứng dụng** sẽ dừng kết nối từ xa. Khi mở lại Umi Link, PC tự tạo đường hầm nếu còn thiết bị được cấp quyền. Ứng dụng không tự thêm mục chạy cùng Windows.
- Khi dùng **Địa chỉ nhanh**, mỗi phiên có thể nhận tên miền khác. Điện thoại tự tìm địa chỉ mới nếu đã đăng ký. Chờ tên miền hoạt động, có thể mất hơn 10 phút. Đừng liên tục tạo lại đường hầm trong thời gian này. USB và Wi-Fi vẫn hoạt động độc lập.
- Nếu bạn đã tắt tự tìm, trên Windows mở **Tùy chọn Internet → Hiện địa chỉ** rồi sao chép tên miền. Trong lúc điện thoại chờ kết nối, chọn **Địa chỉ Internet → Nhập địa chỉ thủ công**. Chỉ nhập tên miền đang hiện trên PC bạn đã ghép. Không đăng công khai địa chỉ, dù mỗi kết nối vẫn phải xác thực.
- Để đổi điện thoại hoặc thu hồi quyền, vào **Thiết bị** trên PC. Tắt **Internet** dưới tên máy để ngắt riêng quyền từ xa. Tắt **Nguồn PC** để xóa khóa xác nhận của máy đó. **Hủy ghép** ngắt và thu hồi cả quyền cục bộ. Nếu cấp lại sau khi thu hồi, hãy kết nối gần PC để đăng ký lại.
- Điện thoại hiển thị **Thử lại ngay** nếu mất tuyến Internet. Nếu cần làm việc ngay cạnh máy, chọn **USB** hoặc **Wi-Fi** trong khi chờ.

### Tên miền riêng

Với người đã có tên miền và đường hầm do mình quản lý, tạo [tuyến TCP của Cloudflare Tunnel](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/routing-to-tunnel/protocols/) trỏ tới `tcp://127.0.0.1:42764` trên chính PC. Chọn **Tên miền riêng**, nhập tên như `link.example.com` rồi lưu. Kết nối điện thoại cục bộ một lần nữa. Chỉ dùng cấu hình chuyển được WebSocket nhị phân tại `/umi/v1` mà không yêu cầu phiên đăng nhập bằng trình duyệt. Không nhập token dịch vụ vào ứng dụng và không tắt chính sách bảo vệ sẵn có của tổ chức.

Trong chế độ này, Umi Link chỉ mở bộ nhận trên địa chỉ vòng lặp khi chạy. Người dùng quản lý bộ kết nối và DNS. Khi thoát, Umi Link đóng bộ nhận, không can thiệp dịch vụ đường hầm của bạn. Chế độ tên miền riêng không gửi bản tin tự tìm. Không cần chuyển tiếp cổng trên bộ định tuyến.

### Đường đi của dữ liệu

- PC chạy kết nối đi ra. Mọi lượt ghép ban đầu, cấp khóa tự tìm và đăng ký khóa nguồn đều cần USB hoặc Wi-Fi nội bộ. Một điện thoại mới không thể ghép qua địa chỉ Internet.
- Bên trong WebSocket bảo mật, PC và điện thoại thiết lập TLS có xác thực hai chiều. Cả hai đối chiếu chứng chỉ với lần ghép cục bộ. PC còn yêu cầu điện thoại chứng minh có khóa Internet riêng bằng thử thách mới cho từng phiên. Địa chỉ Internet không phải thông tin đủ để đăng nhập. Nội dung trò chuyện, ảnh và video đi trong lớp TLS này. Các dịch vụ mạng vẫn có thể thấy địa chỉ kết nối, thời điểm và lưu lượng.
- Với địa chỉ nhanh và tự tìm, mỗi điện thoại có một kênh ngẫu nhiên và khóa riêng. PC mã hóa địa chỉ cùng thời gian phát hành, hết hạn bằng AES-256-GCM trước khi gửi tới [ntfy.sh](https://docs.ntfy.sh/subscribe/api/). Bản tin có hiệu lực 6 giờ và được làm mới định kỳ khi ứng dụng chạy. Khóa nhận không gửi cho bên trung gian. Ứng dụng không đưa nội dung Codex, mã ghép, câu hỏi hoặc thông báo trò chuyện lên dịch vụ tìm địa chỉ.
- [Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/) là dịch vụ dùng thử. Kết nối phụ thuộc nhà mạng, DNS và khả năng cung cấp dịch vụ của bên trung gian. Ứng dụng chỉ báo sẵn sàng khi kiểm tra được đường truyền hoặc đang có phiên Internet đã xác thực.

## Theo dõi PC

Sau khi kết nối, mở thanh bên Codex và chạm biểu tượng **Theo dõi PC** bên cạnh nút nguồn. Nếu đang ở Kết nối hoặc Cài đặt, chọn tab **Theo dõi**. Trang này dùng cùng phiên với chat, không chiếu hình ảnh màn hình, không tạo màn hình ảo.

![Trang Theo dõi](preview/android-monitor.png)

- Chạm biểu tượng bốn góc để vào toàn màn hình. Đặt ngang hoặc dùng nút xoay. Nhấn Quay lại để thoát toàn màn hình. Từ 1.12.0, **Tiết kiệm pin** mặc định bật. Lá xanh cạnh tên kết nối cho biết chế độ này đang hoạt động. Màn hình sẽ ngủ theo hẹn giờ Android, trừ khi bạn chọn **Giữ sáng khi toàn màn hình**.
- Theo dõi tải CPU, RAM đã dùng và tổng RAM, thời gian chạy, tốc độ tải xuống và tải lên toàn PC, chỗ trống trên ổ Windows và pin nếu có. Tốc độ mạng là lưu lượng quan sát, không phải phép đo băng thông tối đa. Dấu gạch ngang xuất hiện khi chưa đủ hai mẫu hoặc thiết bị không có số liệu.
- Chạm **Codex** để mở hạn mức và giờ hồi từng tài khoản. Tổng có thể vượt 100%. Nếu tắt **Chia sẻ hạn mức** hoặc **Chia sẻ thông số máy** trên PC, phần tương ứng sẽ ẩn.
- Mở **Thiết bị** trên PC và cấp **Âm thanh PC** cho đúng điện thoại, hoặc yêu cầu từ **Quản lý quyền** rồi duyệt trên Windows. Chạm biểu tượng loa hoặc mic một lần để đổi trạng thái ngay. Dấu gạch chéo cho biết đang tắt tiếng. Nếu đổi tai nghe hoặc Windows chưa xác nhận, hãy kiểm tra trạng thái mới. Ứng dụng họp có thể dùng thiết bị riêng hoặc có nút tắt tiếng độc lập.
- **Chụp màn hình PC** cần bản 1.10.2 trở lên ở cả hai máy. Khi nút **Chụp** có khóa, chạm để mở **Quyền trên PC**, yêu cầu quyền rồi duyệt trên PC. Cũng có thể bật trực tiếp ở mục **Thiết bị** của Windows. Quyền này tách riêng với âm thanh và chỉ cần cấp một lần.
- Chạm **Chụp** để lưu ngay một ảnh PNG vào **Ảnh → Screenshots** trên PC đang chọn. Nếu đã đổi vị trí thư mục Screenshots trong Windows, ảnh sẽ ở vị trí đó. Nhiều màn hình ghép chung trong một ảnh. Hãy để PC mở khóa. Một số cửa sổ được bảo vệ có thể không hiện trong ảnh. Nếu kết nối ngắt trước khi báo đã lưu, hãy kiểm tra thư mục trước khi chụp lại. Điện thoại chỉ nhận kết quả lưu ảnh.
- Trong **Toàn màn hình**, góc trên bên phải hiện phần trăm pin điện thoại. Tia sét cho biết đang sạc, màu cảnh báo cho biết còn tối đa 20% và chưa sạc. Mức pin điện thoại được đọc cục bộ. Ô **Pin PC** bên dưới biểu đồ là pin của máy tính.
- Biểu đồ chỉ giữ tối đa 60 mẫu trong bộ nhớ khi xem. Tiết kiệm pin giảm nhịp cập nhật xuống mỗi 4 giây, dừng hiệu ứng chuyển động và tạm nhả khóa Wi-Fi độ trễ thấp. Khi tắt tiết kiệm pin, trang chuyển về khoảng 1 giây qua USB hoặc Wi-Fi, 2,2 giây qua Internet và giữ sáng khi toàn màn hình. Trên mạng tính phí, nhịp vẫn là 5 giây sau khi chọn **Cho phép lần này**. Đổi mạng, rời trang hoặc đưa ứng dụng xuống nền sẽ kết thúc lần cho phép đó.

### Xếp lưới và hiển thị nhạc

| Cài đặt trên điện thoại | Lưới dọc |
| --- | --- |
| ![Tiết kiệm pin và kiểu nhạc](preview/android-monitor-settings.png) | ![Tay nắm di chuyển và đổi cỡ](preview/android-monitor-grid.png) |

1. Mở biểu tượng lưới ở đầu **Theo dõi PC** hoặc vào **Cài đặt → Theo dõi PC**. Chọn **Sắp xếp tiện ích**. Khi đang sửa, các nút loa, mic và chụp ảnh không phát lệnh.
2. Kéo cụm chấm ở góc trên trái để di chuyển. Kéo mũi tên chéo ở góc dưới phải để đổi kích thước. Chạm vào tên ô để chỉnh từng nấc, di chuyển bằng nút mũi tên hoặc ẩn ô. Chọn **Điều khiển nhanh → Tách loa, mic và chụp ảnh** để xếp từng nút riêng. Chạm tên một nút để gộp lại.
3. Nút **+** cho phép thêm lại tiện ích, xếp gọn khoảng trống và khôi phục lưới mặc định. Mũi tên cong lùi một bước. Chọn **Lưu** để giữ thay đổi hoặc **×** để hủy. Lưới dọc có 4 cột và lưới ngang có 8 cột. Mỗi điện thoại lưu riêng hai lưới cho từng PC. Mở toàn màn hình trước khi sửa để chuyển hướng ngay trong trình chỉnh.
4. Để hiện tên bài, cập nhật Umi Link trên cả PC và Android lên 1.12.0 trở lên, kết nối cùng mạng nội bộ hoặc USB, cấp **Âm thanh PC** rồi bật **Thông số máy trên điện thoại** và **Bài đang phát** trong Cài đặt Windows của Umi Link. Mở nhạc trong ứng dụng hỗ trợ phiên phát hệ thống. Một số ứng dụng không cung cấp nghệ sĩ hoặc thời lượng. Tiêu đề có thể là tên video đang phát trong trình duyệt.
5. Chạm vào bài hát để đọc trọn tên và chọn **Đĩa than**, **Băng cassette**, **Cột nhịp** hoặc **Chữ lớn**. Bạn cũng có thể chọn kiểu khi chưa có bài trong **Cài đặt → Theo dõi PC**. Các hình minh họa không phân tích âm thanh. Ẩn ô nhạc để ngừng yêu cầu thông tin bài đang phát.

### Tùy chỉnh trên Windows

Vào **Tổng quan → Giao diện Theo dõi** hoặc tìm cùng mục trong **Cài đặt**. Xem thử dữ liệu mẫu ở hai hướng. Chọn bảng màu hoặc sửa từng màu nền, CPU và RAM bằng thanh RGB hay mã HEX sáu chữ số. Màu CPU cũng dùng cho hạn mức 5 giờ, màu RAM dùng cho tuần. Bấm **Áp dụng** để lưu trên PC và đồng bộ. **Mặc định** đưa bản xem trước về kiểu gốc, bấm **Áp dụng** để lưu. Đóng bảng trước khi áp dụng sẽ bỏ thay đổi.

![Đổi kiểu và màu trên Windows](preview/windows-monitor.png)

| Quỹ đạo | Sóng |
| --- | --- |
| ![Quỹ đạo](preview/android-monitor-wide.png) | ![Sóng](preview/android-monitor-wave.png) |
| **LED** | **Tối giản** |
| ![LED](preview/android-monitor-led.png) | ![Tối giản](preview/android-monitor-type.png) |

**Đồng hồ** dành phần lớn diện tích cho giờ địa phương của điện thoại.

![Đồng hồ](preview/android-monitor-clock.png)

## Cho Yoga Book ngủ từ xa

Từ Umi Link 1.13.0, điện thoại có thể cho **Lenovo Yoga Book YB1-X90F** đang cắm USB trên PC ngủ. Máy tính bảng không cần cài Umi Link. PC tiếp tục hoạt động và giữ kết nối.

| Khi máy đang thức | Sau khi xác nhận đã ngủ |
| --- | --- |
| ![Bấm Cho ngủ trên trang Kết nối](preview/android-yoga.png) | ![Trạng thái Yoga Book trong bảng Nguồn PC](preview/android-yoga-sleep.png) |

**Thiết lập một lần tại nhà**

1. Cập nhật Umi Link trên Windows và điện thoại. Cắm Yoga Book bằng cáp dữ liệu, bật gỡ lỗi USB và cho phép đúng PC này. Từ bản 1.14.0, có thể cắm thêm điện thoại qua USB cùng lúc. Mục **Cáp USB** hiển thị tên điện thoại và Yoga Book. Các nút cài APK và mở Umi Link chỉ áp dụng cho điện thoại.
2. Trong **Tổng quan → Cáp USB**, mở nút **…** và bật **Cho Yoga Book ngủ từ xa**. Để đổi máy tính bảng, tắt liên kết cũ rồi bật lại với máy mới.
3. Trong **Thiết bị**, bật **Nguồn PC** cho điện thoại tin cậy và kết nối nội bộ một lần cho đến khi thấy **Đã đăng ký**. Quyền này cũng cho phép điều khiển nguồn Windows. Để dùng khi đi xa, thiết lập [truy cập qua Internet](#truy-cập-qua-internet) cho điện thoại đó trước khi rời nhà.

**Khi đi xa**

1. Để PC thức, có Internet và Umi Link chạy ở khay hệ thống. Để Yoga Book cắm USB.
2. Mở **Kết nối** trên điện thoại hoặc chạm biểu tượng nguồn trong thanh bên. Chạm nút làm mới cạnh **Yoga Book** để xem trạng thái hiện tại.
3. Nếu thấy **Đang thức**, chọn **Cho ngủ** trong ô Yoga Book và xác thực bằng vân tay hoặc mã khóa Android. Lệnh này có hiệu lực ngay sau xác thực. Nút **Ngủ PC** bên dưới dành cho Windows.
4. Khi máy báo **Đã ngủ**, nút cho ngủ sẽ ẩn. Nếu không đọc được trạng thái, kiểm tra cáp và quyền USB rồi làm mới. Ứng dụng không gửi lại lệnh cũ khi máy được cắm lại.

## Nguồn PC

Trên Windows, bật **Thiết bị → Nguồn PC** cho điện thoại cần dùng. Điện thoại phải có khóa màn hình. Kết nối qua USB hoặc Wi-Fi tới khi Windows hiện **Đã đăng ký**. Từ đó, có thể gửi lệnh trên các đường truyền được cấp phép.

Trên Android, vuốt mở thanh bên và chạm **biểu tượng nguồn** cạnh **Cài đặt**. Cũng có thể mở **Kết nối → Nguồn PC**. Kiểm tra tên máy, chọn lệnh và bấm **Xác thực**. Android yêu cầu xác thực bằng phương thức hệ thống được hỗ trợ. Mã khóa và dữ liệu sinh trắc học không được gửi cho PC.

| Lệnh | Thời gian để hủy | Kết quả |
| --- | --- | --- |
| Khóa máy | 5 giây | Khóa phiên Windows. Đăng nhập trực tiếp để mở lại |
| Ngủ | 15 giây | PC ngủ nếu phần cứng hỗ trợ. Kết nối có thể ngắt |
| Khởi động lại | 30 giây | Windows khởi động lại. Đăng nhập rồi mở lại Umi Link |
| Tắt máy | 30 giây | Windows tắt theo quy trình bình thường. Cần bật PC tại chỗ để dùng tiếp |

Trong lúc đếm ngược, chọn **Hủy lệnh** trên Windows hoặc trên chính điện thoại vừa gửi. Việc mất phiên mà PC phát hiện, thu hồi quyền hoặc thoát ứng dụng cũng hủy lệnh chưa chạy. Umi Link không cho ngủ, tắt hoặc khởi động lại khi có tác vụ do Umi Link đang chạy. Hãy lưu công việc trong ứng dụng khác. Windows có thể yêu cầu xử lý tệp chưa lưu. Không thể dùng một lệnh đã xác nhận cho máy, tác vụ hoặc phiên khác.

Nếu thay đổi khóa màn hình làm khóa ký không còn dùng được, hãy kiểm tra lại bảo mật Android. Tắt rồi bật lại quyền **Nguồn PC** trên PC và kết nối qua USB hoặc Wi-Fi để đăng ký khóa mới.

## Umi Link chạy nền trên Windows

Khi đã ghép máy, chạy tệp chương trình trực tiếp sẽ khởi động dịch vụ ở khay hệ thống. Trình cập nhật cũng khởi động lại ở khay. Khi cần mở cửa sổ, nhấp đúp biểu tượng khay, chọn **Mở Umi Link** hoặc dùng lối tắt của bộ cài. Lần cài mới chưa ghép máy sẽ hiện giao diện để thiết lập. Tham số `--background` luôn khởi động nền, còn `--show` dùng để chủ động mở giao diện.

Yêu cầu ghép, duyệt quyền, thao tác nguồn và bản cập nhật chỉ thay đổi trạng thái trên khay khi Umi Link ở nền. Di chuột lên biểu tượng để đọc trạng thái. Mở cửa sổ để xử lý các yêu cầu còn hiệu lực. Chọn **Thoát** ở khay để ngắt hẳn kết nối.

## Khi dùng mạng ngoài

Nếu chuyển từ Wi-Fi sang dữ liệu di động hoặc ngược lại, hãy giữ ứng dụng mở. Điện thoại kiểm tra xem PC còn trả lời trên kết nối hiện tại không. Khi kết nối bị treo, ứng dụng tự tạo kết nối mới với đúng PC đã ghép. Bạn cũng có thể bấm **Thử lại ngay** khi đang kết nối. Chọn **Internet** nếu chỉ muốn dùng đường Internet, hoặc **Tự động** để ưu tiên cáp USB và mạng nội bộ khi về nhà.

Khi điện thoại mất hẳn mạng, ứng dụng đợi mạng trở lại. Nếu hết ngân sách dữ liệu, chuyển sang USB, Wi-Fi không tính phí hoặc điều chỉnh ngân sách. Sau khi bấm **Hủy** hoặc **Ngắt kết nối**, bạn cần chọn lại PC. Nếu Umi Link báo danh tính PC không khớp, hãy kiểm tra PC và thông tin ghép trước khi tiếp tục.

## Khi PC khởi động lại

Nếu ứng dụng Windows đóng rồi mở lại trong khi bạn đang soạn tin trên điện thoại, cứ giữ Umi Link mở. Điện thoại chờ PC tải thanh bên và giữ đúng hội thoại cùng bản nháp trên màn hình. Bạn có thể gửi khi thư mục đã sẵn sàng. Tin nhắn không tự gửi lại khi mạng hồi phục.

Nếu PC thu hồi quyền chia sẻ, Umi Link không đặt bản nháp của dự án cũ vào dự án khác. Bản nháp chỉ được giữ trong phiên giao diện hiện tại và tách riêng theo máy đã ghép. Nếu thoát hẳn ứng dụng Android, xóa dữ liệu hoặc cài lại APK, hãy sao chép nội dung cần giữ trước.

## Trả lời câu hỏi của Codex

1. Chạm thẻ **Codex cần bạn trả lời** phía trên ô nhập hoặc vuốt sang phải và chọn **Cần phản hồi**. Nếu có nhiều yêu cầu, chạm tên hội thoại ở đầu biểu mẫu để chuyển. Bạn vẫn có thể quay lại chat đang đọc.
2. Chạm một lựa chọn hoặc gõ vào ô **Hoặc tự viết câu trả lời…**. Với nhiều câu hỏi, kéo dọc để xem đủ các câu. Kiểm tra tên dự án và nội dung, sau đó bấm **Gửi trả lời**. Umi Link không tự chọn phương án được gợi ý.
3. Đóng biểu mẫu nếu muốn trả lời sau. Bản nháp câu trả lời được giữ riêng cho từng yêu cầu trong bộ nhớ của phiên hiện tại. **Bỏ qua → Xác nhận bỏ qua** đóng yêu cầu mà không gửi đáp án.
4. Khi Codex đề nghị chạy lệnh hoặc sửa tệp, đọc kỹ nội dung trước khi bấm **Cho phép một lần**. Quyền sửa của thư mục vẫn do PC quyết định. Biểu mẫu bí mật và các quyền ngoài phạm vi hỗ trợ cần xử lý trên PC.
5. Khi mất kết nối sau khi bấm gửi, giữ biểu mẫu mở. Từ 1.15.0, điện thoại hỏi lại PC bằng mã lần gửi. PC trả kết quả cho đúng điện thoại và đúng câu hỏi. Nếu thấy **Chưa có xác nhận**, hãy kiểm tra câu hỏi hoặc lịch sử trước khi tự gửi lại. Việc một câu hỏi biến mất có thể do bạn đã trả lời trên thiết bị khác. Ứng dụng không tự bấm gửi lần hai.

### Nguồn câu hỏi

- **Lượt chạy ở chế độ cơ bản** nhận biểu mẫu trực tiếp qua Codex App Server, cả khi bạn đang đọc một dự án khác. Chế độ câu hỏi được bật riêng cho phiên do Umi Link mở.
- **Lượt do Codex Desktop xử lý** cần bật **Dự án → Đồng bộ thanh bên Codex** và **Tổng quan → Câu hỏi từ Codex Desktop** trên PC. Cần mở đúng cuộc trò chuyện, giữ biểu mẫu trong cửa sổ Codex và không thu nhỏ cửa sổ đó. Umi Link nhận diện các biểu mẫu tiếng Việt hoặc tiếng Anh có nút Bỏ qua và Gửi hoặc Tiếp tục.
- **Nếu Codex đang ở sau cửa sổ khác**, với cả hai máy từ bản 1.10.2 và điện thoại có **Toàn quyền Codex**, bạn có thể chọn một đáp án có sẵn và bấm **Gửi trả lời**. Bấm **Vẫn gửi lựa chọn** nếu đồng ý để Codex có thể hiện lên trước trên PC. Bấm **Để sau** để giữ lựa chọn. Xác nhận chỉ dùng một lần, cho đúng đáp án trên đúng thiết bị trong 60 giây. Tự viết đáp án hoặc bỏ qua vẫn cần cửa sổ Codex ở trước cùng.
- **Khi có câu hỏi chưa trả lời**, bạn vẫn có thể gửi thêm tin. Câu hỏi có thể yêu cầu Codex đợi hoặc cho phép tiếp tục làm việc. Tin bổ sung không thay cho đáp án. Để trả lời, dùng thẻ **Codex cần bạn trả lời**. Các chat khác vẫn có thể chạy.
- Khi bạn tự viết đáp án, Umi Link kiểm tra đúng biểu mẫu, điền nội dung, đọc lại và bấm gửi một lần khi nút sẵn sàng. Điện thoại giữ bản nháp cho đến khi có xác nhận. Nếu chưa rõ kết quả, kiểm tra câu hỏi trên PC trước khi thử lại. Với cùng một bản nháp vẫn còn trong đúng biểu mẫu, ứng dụng thử gửi mà không dán lần nữa. Nếu trên PC có nội dung khác, hãy hoàn tất ở PC. Chức năng trả lời câu hỏi không truyền hình ảnh màn hình PC hoặc cho phép gửi phím và tọa độ tùy ý.
- Câu hỏi nằm trong một tin nhắn thông thường vẫn là tin nhắn. Hãy trả lời bằng ô chat. Chỉ biểu mẫu có yêu cầu trả lời hoặc xác nhận mới sinh thông báo.

### Chỉ báo khi cần phản hồi

Trong thanh bên Android, mở **Cài đặt**. Hai công tắc hoạt động độc lập.

- **Báo khi Codex làm xong** hiện nút **Xem** khi đang trong ứng dụng. Khi dùng ứng dụng khác, cho phép thông báo và bật **Quyền và kết nối nền → Giữ kết nối nền**. Chạm **Codex đã làm xong** để mở đúng chat trên PC đang kết nối. Lượt lỗi hoặc bị dừng không được báo thành công. Lần kết nối đầu tiên không báo lại các lượt cũ.
- **Báo khi cần phản hồi** mở đúng biểu mẫu trên máy đã ghép. Khi xử lý xong hoặc mất kết nối, thông báo yêu cầu được gỡ. Thông báo không ghi nội dung câu hỏi, đáp án, lệnh hoặc đường dẫn.

Khi bật **Giữ kết nối nền**, Android có một dòng trạng thái im lặng. Bấm **Ngắt kết nối** ở dòng này để ngừng nhận. Tắt **Báo khi cần phản hồi** nếu chỉ muốn xem thẻ trong ứng dụng. Muốn ngừng cả dịch vụ nền, tắt thêm **Giữ kết nối nền**. Khi đã đóng hẳn Umi Link, tắt quyền thông báo hoặc hệ thống dừng ứng dụng nền, điện thoại không thể đảm bảo nhận câu hỏi. Trên Xiaomi, hãy kiểm tra quyền thông báo và giới hạn pin nếu thường xuyên mất kết nối khi tắt màn hình.

## Tiếp tục chat đang có trên PC

1. Cập nhật Umi Link ở cả hai máy. Dùng cùng tài khoản Windows với Codex Desktop. Mở **Dự án** trên PC, chọn từng thư mục muốn chia sẻ hoặc bật **Đồng bộ thanh bên Codex**.
2. Vào **Thiết bị** trên PC. Dưới tên đúng điện thoại, bật **Toàn quyền Codex** và chọn **Cho phép thiết bị này**. Nếu bạn dùng Codex Desktop ở chế độ toàn quyền, thiết bị này có thể yêu cầu chạy lệnh, sửa và xóa tệp ngoài dự án. Chỉ cấp cho máy tin cậy. Quyền Internet và Nguồn PC vẫn được quản lý riêng.
3. Vuốt sang phải trên điện thoại. Chọn **Dự án** hoặc **Gần đây**, chạm tên chat đang dùng. Với quyền dùng chat PC, bạn có thể gửi thẳng và mở bộ chọn mô hình ở đầu màn hình. Để trả lời biểu mẫu, dùng **Cần phản hồi**.
4. Khi chat rảnh, PC chuyển tin vào đúng cuộc trò chuyện. Khi chat đang chạy hoặc còn câu hỏi, bạn có thể chọn cách gửi ngay phía trên ô soạn tin.

### Chuyển chat về Codex PC

Từ 1.16.0, trên Windows vào **Umi Link → Tổng quan → Ưu tiên Codex Desktop**. Công tắc này mặc định tắt. Chỉ bật khi bạn đồng ý để tin gửi tay từ thiết bị có **Toàn quyền Codex** đưa cửa sổ Codex lên trước, kể cả khi bạn nhắn qua Internet.

- **Trên PC** ưu tiên mở đúng chat rảnh, chat mới hoặc chat song song trong Codex Desktop. Bạn có thể đọc trên điện thoại và tiếp tục trong cùng chat trên máy tính. Nếu Desktop chưa nhận tin hoặc Windows đang khóa, Umi Link kiểm tra lại hàng đợi rồi chạy nền khi có thể. Không cần gửi lại.
- **Chạy nền** giữ nguyên cửa sổ PC. Chạm tên chế độ trên ô nhập để đổi. Ứng dụng nhớ lựa chọn cho từng PC. Lịch hẹn luôn chạy nền. Tin bổ sung vào lượt đang chạy vẫn đến đúng lượt.

Codex chỉ cho một ứng dụng điều khiển một chat tại một thời điểm. Nếu PC báo **Đang mở trong ứng dụng khác**, hãy mở đúng chat trong Umi Link. Khi thấy **Chạy nền**, bạn có thể tiếp tục nhắn ở đây trong khi chờ.

1. Trên Windows, bấm **Chạy nền** hoặc mũi tên **Mở trong Codex Desktop** ở đầu chat. Chọn **Mở khi xong** để giữ công việc đang chạy. Chọn lại **Hủy mở khi xong** để bỏ yêu cầu mở cửa sổ.
2. Nếu cần dùng Codex Desktop ngay và chấp nhận kết thúc lượt, chọn **Dừng và mở ngay**. Thao tác này cũng dừng câu hỏi chưa trả lời. Nội dung đã lưu vẫn nằm trong cùng chat. Umi Link không tự nhắn tiếp.
3. Trên điện thoại, chạm **Chạy nền** để xem cách tiếp tục trên PC. Bạn có thể đợi hoặc chọn **Dừng để chuyển**. Sau khi lượt kết thúc, nếu cảnh báo trên PC vẫn còn, bấm **Thử lại** trong Codex. Không cần tạo nhánh.

### Chat song song và bổ sung

Cập nhật cả hai máy lên 1.16.0 và cấp **Toàn quyền Codex** cho điện thoại tin cậy. Khi chat bận, điện thoại chọn **Chat song song** mặc định. Mỗi PC nhớ riêng lựa chọn gần nhất.

- **Chat song song** mở một hội thoại khác trong cùng thư mục. Codex kế thừa lịch sử đến lượt hoàn tất gần nhất, bỏ qua lượt đang chạy và câu hỏi còn mở. Nếu đây là lượt đầu tiên, chat mới bắt đầu với tin bạn vừa viết. Hãy ghi rõ việc cần làm nếu có chi tiết chỉ xuất hiện trong lượt đang chạy. Nhấn **Chat gốc** để quay lại. Hai chat có thể cùng sửa tệp trong cùng thư mục, nên giao các việc độc lập và tránh để hai bên sửa cùng một tệp.
- Khi có mạng lại, điện thoại kiểm tra kết quả của đúng lần gửi. Nếu bạn vẫn ở chat gốc, ứng dụng mở chat mới khi PC xác nhận. Nếu bạn đã chuyển chat hoặc đang viết tin khác, bấm **PC đã nhận tin · Mở chat** để xem kết quả. Sau khi nút này ẩn, bạn có thể tìm lại chat trong **Gần đây**.
- **Bổ sung** giữ yêu cầu ở chat hiện tại. Với lượt do Umi Link mở, tin được thêm trực tiếp vào lượt đang chạy. Với lượt do Desktop giữ, Umi Link thử **Chuyển hướng** trên đúng tin. Các tin bổ sung gần nhau được xử lý theo thứ tự gửi. Nếu muốn trả lời biểu mẫu, chọn **Codex cần bạn trả lời**.
- **Hẹn gửi** vẫn gắn với chat mà bạn đã chọn lúc đặt lịch. Chế độ song song chỉ áp dụng cho tin mới gửi tay trên điện thoại.

### Khi chọn Bổ sung

**Khi tin còn chờ**, Umi Link kiểm tra lại cả sau khi bạn trả lời. Từ Windows 1.10.2, tin gửi tay từ Umi Link có thể đánh thức chat rảnh trong nền. Nếu Desktop giữ lượt hiện tại, Umi Link chỉ tự bấm **Chuyển hướng** khi đúng cửa sổ ở trước cùng, đã ngừng gõ, không có bản nháp và nhận diện được đúng hàng. Thao tác bổ sung này không tự chuyển cửa sổ hay đổi chat.

Nếu PC đang hiển thị đúng chat sau một ứng dụng khác, chạm **Chuyển hướng** cạnh tin đầu hàng đợi, kiểm tra nội dung rồi chọn **Chuyển hướng ngay**. Thao tác có thể đưa Codex lên trước. Cần PC mở khóa, cửa sổ không bị thu nhỏ và nút trực tiếp **Chuyển hướng** hoặc **Steer** khả dụng. Nếu thiếu điều kiện, hãy để tin chờ. Nút chỉ dành cho tin của thiết bị gửi, còn khớp với lượt ban đầu và được Umi Link theo dõi. Không cần gõ lại tin.

Với tin gửi tay, **Đã bổ sung vào lượt đang chạy** nghĩa là lịch sử cho thấy đúng mã tin trong đúng lượt. **Tin đang chờ trong đúng hội thoại trên PC** nghĩa là Codex đã lưu tin vào hàng đợi của chat gốc. Umi Link tự mở lượt cho chat rảnh. Khi còn câu hỏi trong chat, hãy trả lời trên thẻ của Codex. Các chat khác có thể chạy ngay. Không gửi lặp. Nếu mất cả xác nhận, kiểm tra hàng đợi và lịch sử trước khi thử lại. Lịch hẹn có quy tắc riêng ở phần dưới. Chat đã lưu trữ cần khôi phục trước khi gửi.

Chưa bật quyền này, điện thoại vẫn có thể đọc nội dung được chia sẻ và dùng chế độ cơ bản để tạo chat, tiếp tục các chat do Umi Link quản lý. Chế độ cơ bản tuân theo quyền thư mục. Trong lúc lượt cơ bản đang chạy, chờ nó kết thúc trước khi nhập ở Codex Desktop. Umi Link đóng tiến trình giữ quyền ghi khi xử lý xong. Cả hai chế độ chat đều dùng được qua Wi-Fi mà không cần root, gỡ lỗi USB hoặc Trợ năng.

## Hẹn gửi

- Mở một cuộc trò chuyện có nhãn **Codex PC**. Gõ vào ô nhập rồi chọn **Hẹn gửi** phía trên, hoặc mở **Hẹn gửi** trước rồi soạn tin. Chọn **5 phút**, **15 phút**, **1 giờ**, **Mai 8h** hoặc chọn ngày và giờ theo đồng hồ thiết bị. Kiểm tra tên chat và thời điểm trên nút gửi. Đợi xác nhận đã đặt lịch.
- Chạm **Đã hẹn** trong chat để xem các tin đang chờ. Biểu tượng đồng hồ cạnh **Trò chuyện mới** trên điện thoại mở danh sách của máy đó. Trên Windows, vào **Hội thoại → Tin nhắn đã hẹn** để xem và quản lý lịch của tất cả thiết bị. Dùng bút chì để sửa, thùng rác để hủy trước khi PC bắt đầu chuyển tin.
- PC giữ lịch. Điện thoại có thể tắt mạng sau khi PC xác nhận. Đến giờ cần PC thức, Umi Link đang chạy, kết nối không bị tạm dừng và Codex sẵn sàng. Bạn có thể thu nhỏ Umi Link xuống khay hệ thống.
- **Nhiều chat cùng giờ** được xử lý độc lập từ bản Windows 1.10.1. Khi chat rảnh chưa được mở, Umi Link nạp đúng chat dưới nền để Codex lấy tin đã hẹn. Các tin cùng giờ trong một chat được chuyển theo thứ tự tạo lịch. Không cần chuyển cửa sổ trên PC. Giữ Umi Link chạy đến khi các lượt do ứng dụng mở đã xong.
- **Nếu chat đang bận**, Umi Link thử bổ sung vào đúng lượt hiện tại. Nếu Desktop đang giữ chat và chưa thể chuyển hướng, tin vẫn chờ trong hàng đợi để Codex xử lý sau lượt đó. Nếu có tin từ bên ngoài Umi Link, tin đã sửa hoặc tin không xác định được, ứng dụng để Codex Desktop xử lý. Kiểm tra hàng đợi của chat đó trên PC trước khi gửi lại.
- PC chỉ bắt đầu chuyển tin trong vòng 10 giây kể từ giờ hẹn. Thời gian Codex chờ đến lượt, xử lý và trả lời có thể dài hơn. Sau khi khởi động lại, mọi lịch chưa gửi đã quá hạn chuyển thành **Lỡ hẹn · Chưa gửi**. Không tự gửi bù.
- Mỗi thiết bị giữ tối đa 24 tin văn bản, mỗi tin tối đa 12.000 ký tự, trong vòng 366 ngày. Gỡ ảnh khỏi bản nháp trước khi đặt giờ. Giờ được lưu theo thời điểm tuyệt đối và hiển thị theo múi giờ của thiết bị đang xem.
- **PC đã nhận · Chờ Codex** nghĩa là tin đã vào hàng đợi. Ngay khi Codex xác nhận, Umi Link tự xóa lịch và cập nhật số đếm trên cả PC lẫn điện thoại. Bạn vẫn đọc được tin đã gửi trong cuộc trò chuyện. Mở lại Umi Link trên PC sau khi cập nhật để dọn các lịch thành công từ phiên bản cũ.
- **Codex đã nhận** hoặc **Đã bổ sung vào lượt đang chạy** xuất hiện trong vài giây. Nếu điện thoại mất kết nối, mở lại màn hình hội thoại sau khi kết nối để xem xác nhận. Máy không phát thông báo hệ thống cho tin đã gửi.
- **Chưa xác nhận được** nghĩa là cần kiểm tra lịch sử trước khi gửi lại. Tin **Lỡ hẹn** hoặc **Không gửi được** có thể chọn giờ khác. Những tin này vẫn còn trong danh sách tối đa 7 ngày.
- Sau khi gửi thành công, PC chỉ giữ thông tin tối thiểu để xác nhận trên đúng thiết bị và ngăn yêu cầu trùng. Thông tin này không chứa nội dung hay tên hội thoại và hết hạn sau 7 ngày. Mỗi thiết bị có tối đa 24 xác nhận, toàn PC có tối đa 128.

![Chọn giờ gửi trong một cuộc trò chuyện](preview/android-schedule.png)

## Hạn mức và tốc độ

Chạm **Tổng nhóm** để xem các tài khoản dạng TK 01, TK 02… Mỗi tài khoản có tối đa 100% cho một cửa sổ. Ví dụ, ba tài khoản còn 70%, 80% và 100% sẽ có tổng 250%. Tỷ lệ này thể hiện tổng phần trăm còn lại của các tài khoản.

Mỗi dòng có hai cột **5 giờ** và **Tuần**, kèm giờ hồi theo múi giờ điện thoại, ngày nếu khác hôm nay và thời gian còn lại. Giờ nhỏ dưới số TK là thời điểm lấy mẫu. **Chờ cập nhật** nghĩa là đã qua mốc dự kiến nhưng chưa có dữ liệu mới. **Chưa có giờ** nghĩa là nguồn chưa cung cấp mốc đó. Umi Link không tự cộng hạn mức khi đồng hồ đếm hết.

Umi Link đọc nhóm đang hoạt động và mẫu hạn mức gần nhất mà Cockpit lưu trên PC. Nếu không xác định được nhóm, nhãn **Tổng tài khoản** biểu thị tổng các tài khoản cục bộ có dữ liệu. Tốc độ tok/s lấy từ phản hồi thành công gần nhất có số liệu. Thời điểm lấy mẫu có thể khác thanh Cockpit đang mở. Thời điểm và nguồn nằm trong bảng chi tiết. Không có thao tác đổi tài khoản hoặc đánh thức tài khoản.

Khi không có số liệu Cockpit, app hỏi Codex đang đăng nhập trên PC. Nhãn **Cá nhân** hiển thị phần trăm còn lại theo đúng khung 5 giờ hoặc tuần, kèm mốc đặt lại nếu Codex cung cấp. Một số tài khoản API hoặc nhà cung cấp khác không trả số liệu này. Umi Link không suy đoán số còn lại. Muốn ẩn trên điện thoại, tắt **Hạn mức Codex trên điện thoại** trong cài đặt PC.

- **Kết nối → Đo tốc độ** đo 60 lượt đi và về của bản tin nhỏ.
- PC nối Ethernet và điện thoại dùng cùng Wi-Fi có thể hoạt động không cần cáp. **Tự động** ưu tiên USB. **Ưu tiên độ trễ thấp** chỉ giữ chế độ Wi-Fi hiệu năng cao trong lúc dùng ứng dụng.

## Xử lý nhanh

| Hiện tượng | Kiểm tra |
| --- | --- |
| PC báo Chờ tên miền | Giữ ứng dụng mở và chờ cập nhật DNS. Kiểm tra lại sau vài phút. Chuyển sang USB hoặc Wi-Fi nếu đang ở gần |
| Không có Internet trên điện thoại đã ghép | Kiểm tra cả quyền Internet của máy và công tắc Internet trong Đường truyền. Cập nhật và kết nối cục bộ một lần để nhận cấu hình |
| Không thể xác thực nguồn | Kiểm tra khóa màn hình Android, trạng thái Đã đăng ký trên PC và phiên đang hoạt động. Một yêu cầu hết hạn cần được xác thực lại |
| Không tìm thấy PC | Umi Link phải chạy trên cả hai thiết bị. Kiểm tra Wi-Fi khách, cách ly thiết bị, VPN và mạng con. Dùng **Kết nối bằng IP** trên Android rồi nhập IP của điện thoại ở **Thiết bị** trên PC trong 2 phút |
| Mã ghép không khớp | Hủy ở cả hai đầu. Kiểm tra đúng tên máy, mở lại cửa sổ ghép và chỉ đồng ý khi mã trùng |
| Mất USB | Giữ một điện thoại và tối đa một Yoga Book, dùng cáp dữ liệu, kiểm tra thông báo cấp quyền trên điện thoại. Đổi tạm sang Wi-Fi nếu cần |
| Không có danh sách dự án | Mở **Dự án** trên PC và bật đồng bộ hoặc chia sẻ riêng một thư mục. Dùng nút làm mới trong thanh bên |
| Không thấy câu hỏi | Kiểm tra hai công tắc trên PC, giữ đúng biểu mẫu Desktop đang mở hoặc kiểm tra thẻ trong chat chạy bằng Umi Link |
| Không hiện thông báo | Kiểm tra quyền Android và kênh **Codex cần phản hồi**. Xem điện thoại còn kết nối, ứng dụng có bị dừng nền hay không |
| Chưa tìm thấy Codex hoặc không kết nối được | Mở Codex trong ChatGPT trên Windows, kiểm tra đăng nhập, cập nhật ChatGPT rồi chọn Kết nối lại. Nếu gói ứng dụng không chứa bộ xử lý Codex, có thể dùng bản Codex cài riêng |
| Thiếu hạn mức | Xem nhãn tổng hoặc Cá nhân, kiểm tra chia sẻ hạn mức trên PC. Hạn mức không được cung cấp sẽ để trống |
| Cần dừng hẳn | Vào **Cài đặt → Thoát ứng dụng** trên PC. Nút X có thể thu xuống khay. Để thu hồi thiết bị, vào **Thiết bị** và hủy ghép |

## Dữ liệu và quyền

Chỉ ghép điện thoại bạn tin cậy. Mã ghép bắt nguồn từ chứng chỉ của hai máy. Sau khi ghép, kết nối kiểm tra chứng chỉ đã lưu. Bản Windows lưu danh tính và cài đặt bằng DPAPI của tài khoản hiện tại trong `%USERPROFILE%\.umilink`. Android dùng Android Keystore. Kho này cũng chứa không gian làm việc riêng trên PC. Không xóa nếu đang có tệp cần dùng.

Trên LAN, PC thông báo mã nhận diện cục bộ qua UDP 42762. Khi cửa sổ ghép đóng, máy lạ chỉ thấy tên rút gọn. Trong lúc ghép, PC quảng bá tên hiển thị. Tên nên ngắn và không chứa thông tin nhạy cảm. Khi bạn chọn kết nối, PC kết nối tới cổng TCP 42763 của điện thoại. USB dùng ADB reverse tới cổng cục bộ 42761. Không chuyển tiếp các cổng này ra Internet.

Công tắc đồng bộ cho phép máy đã ghép đọc các hội thoại cục bộ hiện có, gồm cả kho lưu trữ. Để giới hạn phạm vi, tắt đồng bộ, kiểm tra quyền câu hỏi và chỉ chia sẻ những thư mục cần dùng.

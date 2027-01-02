# Kiểm thử Umi Link 1.17.1

## Phiên bản 1.17.1

- Trong `tests/composer.test.mjs`, giữ trạng thái soạn chữ của bàn phím khi nhập `/skills` và `@ghi`. Kiểm tra danh sách hiện ngay, Enter trong lúc soạn chữ không chọn hay gửi, chạm chọn kết thúc từ đang soạn và giữ đúng phần còn lại của bản nháp.
- Trên Android có bật dự đoán từ, mở thông báo hoàn tất và gõ `/skills` vào chat vừa mở. Khi bàn phím vẫn gạch chân chữ, chạm **Chọn kỹ năng Codex**, chọn một mục, rồi gõ tiếp. Danh sách phải lọc đúng nhóm, không khôi phục bộ lọc cũ và không tự gửi.

## Phiên bản 1.17.0

- Dựng giao diện bằng `npm run build`, chạy `node --test tests/composer.test.mjs tests/media-native.test.mjs`. Kiểm tra cả bàn phím tiếng Việt, màn hình hẹp, đóng gợi ý, thu hồi quyền, đổi dự án, phục hồi bản nháp và mở thông báo. Kiểm thử Java dùng đồng hồ giả để kiểm tra mốc ngay trước, đúng và sau 2 giờ.
- Chạy `dotnet test tests/UmiLink.Tests.csproj -c Release`. Xác nhận cùng tên tệp ở hai thư mục có hai mã chọn, dữ liệu riêng không lẫn vào gợi ý, mục đã tắt bị loại, lượt bị hủy không được báo xong và không báo lặp khi nhận lại cùng một lượt.
- Chạy `node tests/schedule-codex.mjs 3 composer` trên Windows có Codex. Kịch bản dùng thư mục Codex tạm và máy chủ mô hình trên máy cục bộ. Xác nhận ứng dụng đọc đúng kỹ năng mẫu, chỉ gửi một tin, quyền sai bị từ chối và chỉ có một kết quả hoàn tất trong đúng chat.
- Trên Android, cho phép thông báo, bật kết nối nền, tắt riêng **Báo khi cần phản hồi** và hoàn thành một yêu cầu từ PC. Kiểm tra thông báo ngoài ứng dụng, chạm mở đúng chat, đổi PC và kiểm tra không báo lại lịch sử. Kiểm tra thêm khi quyền thông báo bị chặn.

## Phiên bản 1.16.1

- Chạy `dotnet test tests/UmiLink.Tests.csproj -c Release --filter FullyQualifiedName~NewProfilesPairLocally` trên Windows. Hai hồ sơ tạm phải có danh tính và thư mục riêng khác nhau. Ghép một thiết bị qua TLS cục bộ, cấp riêng Internet, yêu cầu xác nhận lưu khóa rồi mở lại hồ sơ. Kết nối qua đường từ xa mô phỏng phải vào đúng PC. Thu hồi quyền phải đóng kết nối và xóa khóa từ xa. Kịch bản không dùng tài khoản thật hoặc mở đường hầm công cộng.
- Trong thử nghiệm mạng riêng biệt, dùng một hồ sơ thử trống, chứng thư mới, không có dự án, quyền Desktop hoặc phiên Codex. Sau khi ghép cục bộ và ngắt đường trực tiếp, kiểm tra Cloudflare Tunnel, nhận lại địa chỉ mã hóa, xác minh WSS và TLS hai chiều, nhận phản hồi đồng bộ rồi thu hồi quyền. Đây là phép thử qua Internet với đầu điện thoại mô phỏng. Để kiểm tra nhà mạng, làm theo [hướng dẫn trên Android](../README.md#kết-nối-khi-ở-xa).
- `scripts/check-distribution.ps1` kiểm tra danh sách tệp trong ZIP và APK, đối chiếu tài liệu và APK nhúng. Bản sao có thêm tệp hồ sơ giả phải bị từ chối. Ảnh hướng dẫn lấy từ dữ liệu mẫu trong `scripts/preview-monitor.mjs`.
- Sau khi phát hành, người duy trì có thể chạy thủ công [Check the public Windows installer](https://github.com/TDUmii/UmiLink/actions/workflows/check-clean-windows.yml). Phép thử tải bản công khai đúng phiên bản mã nguồn, kiểm chữ ký và tệp, cài theo người dùng trên máy Windows tạm thời, mở ứng dụng rồi kiểm tra WebView2, trạng thái ghép, thư mục và quyền mặc định. Không nhập tài khoản cá nhân lên máy kiểm thử. Phép thử này không xác nhận quyền sử dụng Codex của một tài khoản cụ thể.

## Phiên bản 1.16.0

- Chạy `node tests/schedule-codex.mjs 3 handoff`. Hai tiến trình Codex trong thư mục thử tái hiện lỗi `active writer`. Kiểm tra mở đúng chat khi lượt hoàn tất, dừng có xác nhận, hủy mở và từ chối yêu cầu cũ. Xác nhận tin trong lịch sử chỉ xuất hiện một lần.
- Chạy `node tests/schedule-codex.mjs 3 desktop`. Dùng một Codex app-server thứ hai thay cho thao tác mở cửa sổ. Bốn tin đến chat cũ, chat đã nạp sẵn, chat mới và chat song song. Hai trường hợp còn lại mô phỏng không mở được ứng dụng và mở thành công nhưng không nhận tin. Kiểm tra cả sáu mã tin và hàng đợi cuối.
- Hai phép thử dùng mô hình giả lập trên máy cục bộ và không yêu cầu tài khoản thật. Trên Windows có Codex Desktop, kiểm tra thêm bằng cách mở một chat đã hoàn tất, xác nhận đúng mã chat ở trạng thái rảnh, không có tin chờ hoặc lượt mới.
- Chạy `node --test tests/desktop-route.test.mjs` sau khi dựng giao diện. Kiểm tra điện thoại rộng 320, 393, 430 px và Windows. Xác nhận giữ bản nháp, chọn nơi chạy, không tự dừng khi đổi lượt và chỉ Windows có thể bật tùy chọn mở chat.

## Phiên bản 1.15.1

- Trong `tests/schedule.test.mjs`, cho thời hạn ở ô soạn tin kết thúc trước khi nhận xác nhận. Kiểm tra mã tin, dự án, chat đích, nút quay về chat gốc và hành vi khi đang viết tin mới hoặc đã chuyển chat.
- Trong `tests/replies.test.mjs`, ngắt mạng khi đã trả lời và giữ đến khi biểu mẫu hết thời gian chờ. Khi kết nối lại, kiểm tra cả hai trường hợp PC đã xác nhận và PC chưa có kết quả. Chỉ gửi một lệnh trả lời.
- Thử thêm với máy chủ Windows, mã kết nối Android và mô hình cục bộ trong môi trường riêng. Chặn phản hồi từ PC sau khi gửi tin song song, cho kết nối trở lại sau khoảng một phút. Sau đó làm tương tự với câu trả lời trong 21 giây. Kiểm tra mỗi tin chạy một lần, không tự gửi lại, không chuyển sai chat và không báo lỗi khi PC đã nhận.

## Phiên bản 1.15.0

- Chạy `node tests/schedule-codex.mjs 3 parallel` và `node tests/schedule-codex.mjs 3 parallel-first` với Codex có sẵn trên Windows, thư mục thử mới và dịch vụ mô hình mô phỏng cục bộ. Hai yêu cầu phải đến trước khi dịch vụ trả lời yêu cầu đầu. Cả hai kết thúc trước khi trả lời câu hỏi của chat gốc. Kiểm tra lịch sử đã hoàn tất, lượt đầu chưa xong, hàng đợi gốc, mã tin trùng và quyền thiết bị.
- Kịch bản `3 owned` kiểm tra bổ sung ngay khi còn câu hỏi, ngắt một phiên TLS sau khi trả lời và xác thực phiên thứ hai để khôi phục kết quả. Kiểm tra thiết bị hoặc mã câu hỏi khác không lấy được kết quả. Dùng `4 question` để kiểm tra thứ tự khi chủ động giữ tin trong chat bận.
- Kiểm tra bằng giao diện Android mô phỏng trên Chromium ở chiều rộng 320, 393 và 430 px. Các bài trong `tests/replies.test.mjs`, `tests/reconnect.test.mjs` và `tests/schedule.test.mjs` bao gồm phản hồi muộn, giữ bản nháp, đổi PC, tìm chat được tạo khi mất gói, xác nhận theo đúng mã trong lịch sử và chuyển giữa hai cách gửi.
- Kiểm thử Java theo thời gian đơn điệu với kết nối bị ngắt, hội thoại đã nhận tin và tác vụ đang chờ. Trong phép thử bổ sung với WebSocket bảo mật và TLS trên máy cục bộ, dùng mã kết nối Android với môi trường hệ thống mô phỏng. Sáu lần kết nối chỉ ghi nhận một lần gửi, không tự phát lại sau khi ngắt dữ liệu, kẹt bước bắt tay, treo tra cứu địa chỉ, hết ngân sách hoặc hủy kết nối. Phép thử này không đo độ trễ thực tế của nhà mạng.

## Phiên bản 1.14.1

- Thử nâng cấp trên điện thoại Android và Windows với một Yoga Book đang cắm cùng PC. Khi dùng 1.14.0, trạng thái Yoga Book có thể hết thời gian chờ sau khi PC khởi động lại, dù đọc thủ công thành công. Tái hiện ở hai trường hợp chuyển đường trong lúc kiểm tra và trong lúc chờ xác nhận.
- Chạy `node --test tests/yoga.test.mjs tests/reconnect.test.mjs tests/connection.test.mjs` sau khi dựng giao diện. Kiểm tra mỗi kết nối mới chỉ phát một lần đọc, bỏ kết quả từ kết nối cũ, hủy xác nhận cũ và không lặp lại yêu cầu cho ngủ.
- Chạy `node --test tests/media-native.test.mjs` để kiểm tra Java. Bao gồm hai tin đồng thời, xác nhận trung gian và cuối cùng, mã yêu cầu khác, lỗi, hết hạn, tách phiên, câu trả lời và thao tác lưu lịch. Đọc lịch sử và xem trạng thái không giữ đường truyền.

## Phiên bản 1.14.0

- **Gửi đồng thời**. Chạy `node tests/schedule-codex.mjs 6 burst` ba lần trước và sau khi sửa bộ điều phối. Lấy mốc chậm nhất của từng lượt rồi tính trung vị ba lượt. Thời gian xác nhận sáu tin giảm từ 100 xuống 86 ms. Thời gian đến khi chat cuối bắt đầu giảm từ 1.801 xuống 431 ms. Các mốc sau khi sửa lần lượt là 376, 706 và 431 ms. Khi lặp lại năm lượt để kiểm tra việc nhận tin, cả 30 lượt gửi đều hoàn tất đúng một lần.
- **Hẹn nhiều chat**. Thử với `12 barrier` và `24 barrier` trên cùng chương trình. Trong mỗi lần, máy chủ nhận đủ các yêu cầu trước khi trả kết quả đầu tiên. Với 24 chat, mốc xác nhận đầu tiên của từng chat nằm trong khoảng 51–151 ms sau giờ hẹn. Thu đủ 24 kết quả, không còn tin chờ. Các kịch bản `4 same` và `4 mixed` kiểm tra thứ tự và hội thoại đang chạy.
- **Đang có câu hỏi**. Với `4 question`, ba chat khác đã xong trước khi trả lời câu hỏi của chat thứ tư. Hai tin nhắn trong chat đang hỏi được xử lý đúng thứ tự sau khi trả lời. Với `3 owned`, lượt do Umi Link quản lý nhận tin bổ sung ngay và vẫn giữ câu hỏi.
- Các phép đo trên dùng Codex app-server cài trên Windows, dữ liệu thử riêng và phản hồi mô hình giả lập trên máy cục bộ. Đây là thời gian điều phối trên PC, không bao gồm độ trễ Internet hay thời gian suy luận của dịch vụ.
- **USB và quyền**. Cắm đồng thời một điện thoại Android và Lenovo Yoga Book YB1-X90F. Đọc được trạng thái thật của máy tính bảng qua USB và qua phiên TLS thử nghiệm đã xác thực. Không phát lệnh nguồn khi kiểm tra thiết bị thật. Bộ thử mô phỏng kiểm tra việc đổi cáp, chọn đích cài APK, quyền cũ lúc nâng cấp và từ chối yêu cầu khôi phục màn hình hoặc Terminal.
- **Kết nối**. Thử bằng hai đầu TLS cục bộ. Khi các yêu cầu tải lịch sử chiếm hết chỗ thông thường, hai tin nhắn và câu trả lời vẫn được nhận trên cùng kết nối. Giao diện và ảnh minh họa dùng dữ liệu mẫu.

## Phiên bản 1.13.0

- Một Lenovo Yoga Book YB1-X90F thật chạy Android 7.1.1 được nhận diện qua USB. Thử đọc trực tiếp và qua phiên TLS cục bộ dùng cùng quy trình xác thực của đường Internet. Cả hai đều trả về trạng thái ngủ, màn hình tắt. Máy đã ngủ khi thử nên không đánh thức máy.
- Chạy `dotnet test tests/UmiLink.Tests.csproj -c Release --filter FullyQualifiedName~Yoga`. Thiết bị mô phỏng ghi nhận chính xác mã ngủ, kiểm tra lại sau khi gửi, không phát lệnh lần hai và không gọi nguồn Windows. Bao gồm thay máy, nhiều cáp, rút cáp, tắt USB, thay đổi quyền, xác thực sai và dùng lại xác nhận.
- Chạy `node --test tests/yoga.test.mjs` sau khi dựng giao diện. Kiểm tra hai vị trí điều khiển, giao diện Windows và các chiều rộng từ 320 đến 844 px. Ảnh hướng dẫn dùng dữ liệu mẫu. Các bài thử này không xác minh hộp thoại sinh trắc trên điện thoại vật lý hay kết nối từ mạng di động bên ngoài.

## Phiên bản 1.12.0

- Trên Android 15 giả lập, chạy APK đã ký với WebView 124, 720 × 1440 px ở mật độ 2×. Ghép phiên USB mô phỏng qua TLS với hồ sơ PC thử. Kiểm tra bảng dọc có thanh điều hướng và toàn màn hình, pin điện thoại, xoay ngang, chạm mic, chọn băng cassette, kéo đổi chỗ CPU và RAM rồi đổi cỡ ô nhạc. Sau khi cài đè APK thử, kiểu nhạc và lưới ngang vẫn còn, lưới dọc giữ vị trí riêng.
- Đo thời điểm máy chủ nhận các yêu cầu đọc nhạc. Ở trạng thái ổn định, khoảng cách xấp xỉ 4 giây khi tiết kiệm pin và 1 giây khi tắt trên đường USB. Đưa ứng dụng xuống nền thì ngừng hỏi. Kiểm tra cờ giữ sáng của cửa sổ Android trước, trong và sau khi bật **Giữ sáng khi toàn màn hình**. Đây là phép đo hành vi, chưa đo thời lượng pin trên máy thật.
- Phiên thử Android dùng tên bài và thiết bị âm thanh giả lập. Bài kiểm tra Windows riêng đã đọc được trạng thái đang phát, tên bài, nghệ sĩ và tiến độ qua phiên phát hệ thống, không ghi nội dung bài hát vào nhật ký. Để chạy phép thử chỉ đọc, đặt `UMI_TEST_MEDIA_READ=1` và chạy `dotnet test tests/UmiLink.Tests.csproj -c Release --filter FullyQualifiedName~ReadOnlyWindowsMediaProbe`. Các bài thử TLS dùng dữ liệu mẫu để kiểm tra chặn Internet, tắt chia sẻ, thiếu quyền, thu hồi quyền lúc đang chờ, chỉ đọc ô nhạc và nguồn phát không phản hồi.
- Kiểm tra giao diện bằng `node --test tests/desk-grid.test.mjs tests/monitor.test.mjs tests/screen.test.mjs`. Bao gồm 10.000 lần thay đổi lưới, lưu và hủy, tách hoặc gộp ba nút, đổi PC, dữ liệu lưu bị hỏng, ẩn ô nhạc, chỉ giữ đồng hồ, cả bốn kiểu nhạc và màn hình nhỏ có thanh điều hướng. Ảnh minh họa tạo bằng `node scripts/preview-monitor.mjs` với dữ liệu mẫu.

## Phiên bản 1.11.1

- Dùng hai điện thoại mẫu, một máy có tên dài và quyền tạm tắt. Đo tâm công tắc, mép phải và chiều rộng ô ở các độ rộng cửa sổ Windows 850, 1024, 1190, 1280 và 1440 px trên nền sáng và tối. Sai lệch cho phép giữa các ô cùng cột là dưới 1 px. Kiểm tra cả trường hợp chưa cấp quyền Terminal.
- Trên 1.11.0, thử kết nối Wi-Fi trực tiếp tới điện thoại Android, PC 1920 × 1080 và khung ảnh Nhẹ 960 × 540. Chạm giữa ảnh trong tư thế ngang, cửa sổ thử riêng nhận đúng một lần ở 49,9% chiều rộng và 49,8% chiều cao. Phát hiện một máy hiển thị dấu gạch thay vì mức pin sau khi xoay. Bản 1.11.1 đọc thêm mức pin sau khi bố cục ổn định.

## Phiên bản 1.11.0

- **Thẻ ảnh trong hội thoại** được thử với ba ảnh dự án và đường dẫn một ảnh riêng trong thư mục Screenshots mẫu. Kiểm tra cả lịch sử từ máy chủ cũ, đúng mã tệp khi chạm và không yêu cầu tải trước.
- **Màn hình PC** dùng kết nối TLS cục bộ với chứng chỉ thử, màn hình giả lập và bộ ghi thao tác. Kiểm tra phân quyền riêng, từ chối Internet và Wi-Fi sai dải mạng, cấm nhập ở chế độ chỉ xem, tọa độ âm của màn hình phụ, khung hình cũ, mất kết nối, dừng từ hai phía, thay đổi màn hình, khóa Windows và thu hồi quyền khi đang tạo ảnh. JPEG được mã hóa và đọc lại. Khi ảnh tĩnh, khung kế tiếp chỉ chứa thông số và vị trí trỏ.
- **Giao diện** dùng trình duyệt thử với dữ liệu mẫu. Kiểm tra cả hai hướng ở các chiều rộng 320, 393, 668, 844 và 915 px, thao tác ngoài vùng ảnh, chạm, giữ, cuộn, kéo thả, thu phóng, bàn phím, chuyển màn hình và dừng khi về nền. Chạy `node scripts/preview-screen.mjs` để tạo minh họa từ danh sách công việc mẫu.
- **Thử trên thiết bị thật** cần cấp quyền riêng cho một điện thoại tin cậy. Mở một cửa sổ thử trống, kết nối Wi-Fi, chọn Chỉ xem và xác nhận chạm không làm thay đổi cửa sổ. Chuyển sang Điều khiển, thử nhập chữ, cuộn, xoay ngang và dừng từ PC. Thử lại với màn hình khóa và sau khi tắt quyền. Bộ kiểm thử tự động không dùng màn hình cá nhân để thay cho bước này.

## Phiên bản 1.10.2

- Bộ thử Theo dõi kiểm tra bật và tắt mic bằng một chạm, thu hồi quyền, cập nhật pin điện thoại tách biệt với pin PC, thay đổi hướng màn hình, năm bố cục, các chiều rộng từ 320 đến 860 px và xử lý phản hồi chụp đến muộn. Nút Chụp không gửi lệnh mới khi chạm lặp trong lúc chờ.
- Phép thử Windows tạo ảnh PNG từ một màn hình mẫu có tọa độ âm và kiểm tra hai mép ảnh, tên tệp riêng và thu hồi quyền trước lúc ghi. Kết nối USB và Internet mô phỏng qua TLS kiểm tra mã chụp một lần và giới hạn nội dung phản hồi. Các bài này không tự chụp màn hình cá nhân hay thay đổi trạng thái mic thật.
- Dùng `node tests/schedule-codex.mjs 3 owned` để mở lại chat bằng Umi Link và gửi thêm tin trước khi trả lời. Trình thử mô phỏng điện thoại chưa nhận trạng thái lượt mới. Codex nhận cả hai mã tin trong cùng lượt, giữ câu hỏi cho đến khi nhận đúng đáp án và không tạo mục chờ mới.
- Dùng `node tests/schedule-codex.mjs 3 manual` để gửi tin tay vào ba chat rảnh đã đóng. Dùng `node tests/schedule-codex.mjs 3 question` để tạo một câu hỏi trong phiên khác, xếp hai tin vào chat đó và gửi cho hai chat rảnh. Hai chat rảnh hoàn thành trước khi trả lời. Trong chat đầu, hai tin được xử lý đúng thứ tự sau khi trả lời. Không còn tin chờ hoặc lịch hẹn phát sinh từ tin gửi tay.
- Thử với Codex app-server trên Windows, tài khoản thử trống và máy chủ phản hồi mẫu cục bộ. Phiên hỏi dùng yêu cầu phản hồi thật của app-server. Bài thử thay thao tác nút bằng bộ ghi nhận để kiểm tra thứ tự, không thao tác lên cửa sổ Codex cá nhân. Bài thử 24 chat giữ mọi phản hồi cho đến khi đủ 24 yêu cầu, tất cả đều hoàn tất một lần.
- Trên Windows đã mở khóa, đặt biến môi trường `UMI_TEST_BUTTONS=local` và chạy `dotnet test tests/UmiLink.Tests.csproj -c Release --filter FullyQualifiedName~BackgroundControls`. Bài thử chỉ dùng cửa sổ WebView2 riêng. Kiểm tra đáp án và hàng chờ khi cửa sổ ở nền, nội dung đã sửa, thiếu quyền, hai bản xem trước trùng nhau, bản nháp và đối tượng đính kèm. Các phép thử này không chứng minh mọi phiên bản Codex Desktop đều hiện cùng một nút.
- Giao diện điện thoại mô phỏng kiểm tra **Để sau**, đổi đáp án, xác nhận riêng đúng lựa chọn, tin chờ đổi chỗ trong lúc xác nhận và không phát sinh lệnh gửi tin hoặc trả lời câu hỏi khi chỉ yêu cầu chuyển hướng.

## Phiên bản 1.10.1

- Dùng Codex app-server trên Windows, thư mục phiên và danh tính Umi Link riêng. Máy chủ trả lời mẫu chỉ lắng nghe trên địa chỉ vòng lặp. Không dùng tài khoản thật, cửa sổ chat hay thao tác của điện thoại sau khi lưu lịch.
- Khi chỉ thêm tin vào hàng đợi của chat chưa được nạp, có thể nhận biên nhận xếp hàng nhưng số lượt không tăng. Nạp lại đúng chat giúp Codex lấy tin từ hàng đợi. Đã kiểm tra lại lịch sử, mã tin, mã chat, số lượt, phản hồi và quyền ghi sau khi Umi Link xử lý xong.
- Thử 3 và 24 chat rảnh cùng giờ, 3 tin cùng giờ trong một chat, và 4 chat gồm một chat bận cùng một chat rảnh do tiến trình Codex khác giữ. Mỗi mã tin chỉ xuất hiện một lần. Những chat cùng tên không cần dùng nút Chuyển hướng trên giao diện.
- Bài thử đồng thời giữ mọi phản hồi đến khi đủ 24 yêu cầu. Trong một lần đo, cả 24 tin được xếp hàng sau 142–431 ms tính từ giờ hẹn. Các yêu cầu đến máy chủ mẫu cách nhau tổng cộng khoảng 31 giây. Tất cả đều có phản hồi và không còn hàng đợi. Đây là kết quả của máy thử, không phải cam kết về thời gian xử lý của mô hình.
- Sau khi khôi phục các gói .NET, chạy `node tests/schedule-codex.mjs 3`, `node tests/schedule-codex.mjs 4 mixed`, `node tests/schedule-codex.mjs 3 same` và `node tests/schedule-codex.mjs 24 barrier` từ gốc dự án. Cần phiên bản Codex hỗ trợ hàng đợi. Các bài kiểm thử .NET riêng kiểm tra mã hàng đợi sai, tin gửi tay, hàng đợi chưa đọc đủ, mất xác nhận, thu hồi quyền, lịch hết hạn và khởi động lại.

## Phiên bản 1.10.0

- Thử bộ đọc Win32 thật qua DLL Rust và .NET x64. Đối chiếu tổng RAM, dung lượng ổ hệ thống, chiều biến thiên bộ đếm CPU, giá trị không có pin, lần đọc đầu, ngắt mạng và khoảng ngừng dài. Kiểm tra ABI, Cargo test, định dạng và Clippy. Kiểm tra lại mã băm của DLL sau khi giải nén từ bản Windows một tệp.
- Đo riêng bước lấy số liệu trên một PC Windows. Đổi thứ tự 6 lượt, mỗi lượt 125 lần gọi cho mỗi cách, sau khởi động nóng. Trung vị thời gian trung bình của các lượt là **0,85 ms** với Rust gồm cả lần gọi từ .NET, **11,19 ms** với đường dự phòng C#. Phần cấp phát đo trên luồng .NET của bộ đọc Rust là 0 byte, chưa tính bộ nhớ bên Win32. Bản C# dùng NetworkInterface, Rust đọc trực tiếp bảng giao tiếp và ưu tiên card vật lý để tránh cộng trùng VPN. Không suy rộng kết quả sang tốc độ Codex hay độ trễ qua mạng.
- Chạy lại phép đo bằng cách đặt biến môi trường `UMI_MEASURE_SENSORS=1` trước khi chạy `dotnet test` với bộ lọc `FullyQualifiedName~MonitorTests` và tùy chọn `--logger "console;verbosity=detailed"`. Biên dịch thư viện Rust trước khi đo.
- Thử tải từ đầu trong thư mục tạm, kiểm tra mã băm 56.006.800 byte của bản Cloudflare Tunnel được chỉ định. Bật riêng bài thử này bằng `UMI_CHECK_CONNECTOR_DOWNLOAD=1`. Bài thử tải không mở đường hầm.
- Kiểm tra TLS trên loopback bằng danh tính thử nghiệm cho nhánh cục bộ và nhánh Internet. Xác minh việc bật Internet chỉ từ PC, xác nhận lưu khóa, thay đổi quyền, tách quyền âm thanh khỏi Terminal, nguồn và Codex. Đọc được cả hai thiết bị âm thanh mặc định thật. Bài kiểm thử điều chỉnh dùng thiết bị thay thế, từ chối trước thao tác ghi khi thử đường đi trên thiết bị thật.
- Giao diện chạy bằng dữ liệu mẫu trong bộ kiểm thử web. Kiểm tra 5 kiểu, 6 bảng màu, lưu và hủy, HEX sai, màn hình 320 × 528 đến 860 × 393, Quay lại, tạm dừng, đổi mạng tính phí, lệnh âm lượng khi thả, xác nhận mic, đổi PC và kết quả trễ. Ảnh trong hướng dẫn được tạo bằng `node scripts/preview-monitor.mjs` với dữ liệu mẫu.

## Phiên bản 1.9.2

- Khi thử chuyển mạng trên Redmi với bản thử 1.9.1, đã gặp tình huống cáp nối lại được nhưng Wi-Fi không tìm được máy. Tách nhịp phát tín hiệu mạng nội bộ khỏi thao tác chờ phản hồi. Ứng dụng giữ một lượt nhận tới khi có dữ liệu hoặc dừng, tránh hủy nhận sau mỗi lần phát.
- Các bài kiểm thử sử dụng cổng nội bộ tạm thời, kiểm tra 16 lần phát trong lúc không nhận phản hồi ngay, phản hồi đến muộn, tắt nhận diện Wi-Fi giữa chừng và dừng khi còn đang chờ. Không sử dụng điện thoại hoặc tài khoản cá nhân trong những bài thử tự động này.

## Phiên bản 1.9.1

- Khi thử luân phiên cáp, Wi-Fi và Internet trên điện thoại thật ở bản 1.9.0, có lần Windows vẫn nghe trên cổng cáp nhưng không nhận phiên mới. Đã tách bước nhận kết nối USB khỏi luồng giao diện và bỏ việc hủy yêu cầu nhận kết nối theo định kỳ.
- Kiểm tra 60 kết nối cục bộ trong ba nhóm. Mỗi nhóm bắt đầu sau thời gian nhàn rỗi, có cả phiên đóng ngay và phiên đọc dữ liệu. Kiểm tra riêng việc tắt USB lúc đang chờ và đổi quyền ngay trước khi nhận kết nối. Chỉ chuyển tiếp khi cài đặt còn cho phép. Chứng chỉ và kiểm tra thiết bị đã ghép vẫn áp dụng cho USB.
- Trên Redmi với giao diện 1.9.0, đã kiểm tra đủ 16 mốc của 8 dòng hạn mức, cuộn tới tài khoản cuối, đối chiếu bốn công tắc quyền và xác minh chữ ký bản công khai bằng trình cập nhật. Trên Windows, bộ cài im lặng khởi động lại dịch vụ ở khay, giữ nguyên ứng dụng ở trước và không tạo cửa sổ WebView khi chưa mở giao diện.

## Phiên bản 1.9.0

- Trên Redmi thật, ở ô soạn trống, thử Ultra, ⚡ và ∞, chạm bên ngoài rồi mở lại để đối chiếu lựa chọn. Quay riêng vùng điều khiển và kiểm tra chuyển động ở cả Ultra và Persistent. Khôi phục Liên tục. Kiểm thử giao diện bao gồm nút Quay lại, giảm chuyển động và chạm tên mô hình khi mức vừa chọn còn đang đồng bộ.
- Đối chiếu nguồn Cockpit cục bộ trong một lần kiểm tra. Cả 8 dòng đều có giờ hồi riêng cho hai khung. Lần đọc sau trả đúng mốc cho từng dòng, không có thư điện tử hoặc mã tài khoản trong kết quả. Kiểm tra thêm trường hợp mốc đã qua và mốc bị thiếu bằng dữ liệu mẫu.
- Dùng tiến trình Codex thật với hồ sơ tách biệt và dịch vụ phản hồi cục bộ. Kiểm tra yêu cầu ở bước sau khi đổi mô hình, suy luận, Fast, Liên tục và khi bổ sung tin trong cùng một lượt. Thử cả lúc tạo và mở lại phiên. Không đổi mô hình trên một tác vụ cá nhân để kiểm thử.
- Tái hiện trường hợp điền ô soạn mà không phát sinh sự kiện nhập trong biểu mẫu WebView2 tách biệt. Kiểm tra 9 tình huống, gồm đáp án tự viết, nhiều dòng, câu kế tiếp, gửi lại nháp trùng, nội dung khác đang soạn, thay đổi cửa sổ và quyền. Kiểm tra riêng điều kiện cửa sổ trước cùng. Chưa gửi thử vào một câu hỏi cá nhân đang chờ trên Codex Desktop.
- Kiểm thử tách quyền giữa các thiết bị, yêu cầu cũ, thu hồi khi quyền đang tạm tắt, xác nhận ngắt Internet, giới hạn quyền và khởi động ở khay. Chưa kiểm tra trực tiếp bản này trên Samsung A17 hoặc qua mạng tính phí.

## Phiên bản 1.8.0

- Ở hồ sơ Codex tách riêng, tạo 50 mục ngắn qua giao thức chính thức rồi đưa vào kho. Trong một lần đo, PC lưu xác nhận sau 22 ms, phía gửi ngắt kết nối và PC hoàn tất 50/50 trong 4,13 giây. Phát lại cùng mã yêu cầu chỉ trả về một biên nhận. Đọc độc lập từ Codex cho thấy cả kho và danh sách đang mở đều trống.
- Ở hồ sơ khác với 50 mục, dùng Android thật qua USB, nhấn giữ, chọn tất cả, xác nhận xóa rồi trở về màn hình chính Android sau 0,47 giây. PC hoàn tất trong 4,51 giây. Có một thông báo riêng tư. Chạm thông báo mở **Tác vụ nền**, báo thành công 50 mục. Đã gỡ kết nối kiểm thử và xác nhận kết nối ban đầu. Số đo là của hai lần chạy với dữ liệu ngắn, không đại diện cho mọi máy hoặc kích thước hội thoại.
- Trên điện thoại thật, kéo từ Liên tục xuống Cao, chạm ∞ để trở về Liên tục và bật Fast trong bảng. Trên Codex Desktop, ở ô soạn trống chưa gửi, thử đổi mức qua lại giữa Max và Rất cao, đổi giữa Astra và Sol, kiểm tra Tiêu chuẩn, Fast và Ultrafast. Đọc lại các giá trị trước khi khôi phục. Đọc bộ chọn trên chat đang chạy vẫn giữ đúng mã lượt. Không gửi tin kiểm thử vào chat người dùng.
- Kiểm thử tự động bao gồm ngắt giữa lệnh, dừng nhóm, thu hồi quyền, không trùng biên nhận, nhận sai thiết bị, đối chiếu sau khi mất phản hồi, chọn 50 mục, màn hình hẹp, đổi mô hình trong khi giữ bản nháp và từ chối mã lượt cũ. Trường hợp đã gửi vào hàng đợi hiển thị khác với bổ sung đã xác nhận.
- Phần chưa xác nhận trực tiếp trên thiết bị là Samsung A17 và việc đổi mô hình giữa một lượt thật đang suy luận qua Internet. Các bài kiểm tra giao diện cùng bộ chọn PC tách riêng không chứng minh mô hình đã dùng cấu hình mới cho bước đã bắt đầu.

## Phiên bản 1.7.1

- 208 kiểm thử .NET và 18 kiểm thử riêng về giao diện hẹn giờ, kết nối đều đạt. Kiểm tra cả tin nhận trực tiếp, tin bổ sung, biên nhận đến trễ, mở lại sau khi đã nhận, thu hồi quyền và nâng cấp từ danh sách cũ lẫn nhiều trạng thái khác nhau.
- Xác nhận tin đã gửi biến mất khỏi danh sách đang mở và số đếm trong chat. Với PC chưa cập nhật, điện thoại cũng ẩn các tin thành công. Các lịch lỡ hẹn, đang chờ Codex và cần kiểm tra vẫn có mặt. Thiết bị không gửi yêu cầu hủy khi tự dọn lịch.
- Trên Codex Desktop, đã đối chiếu mã gửi đầu và mã bổ sung trong cùng một lượt ở hội thoại riêng, mỗi mã xuất hiện một lần. Khi PC chưa hiển thị đúng hàng đợi, ứng dụng rút yêu cầu của mình nếu còn trong hàng đợi và báo trạng thái cho người dùng. Không tự tạo hội thoại thay thế.
- Phiên bản này xác nhận tin đã xuất hiện trong hội thoại. Việc Codex thực hiện xong yêu cầu là một trạng thái riêng.

## Phiên bản 1.7.0

- Đã chạy 203 kiểm thử .NET và 87 kiểm thử giao diện, giao thức và thành phần Android. Trong bộ kiểm thử có 37 điều kiện về ngân sách, 84 điều kiện về ảnh và video, cùng các tình huống ở chiều rộng 320 và 393 px.
- Cài đè APK đã ký trên Android 15 giả lập. Ghim chat trong thanh bên, dừng tiến trình rồi mở lại. Ghim vẫn còn sau khi kết nối lại với PC. Kiểm tra chế độ cơ bản, ghim nhiều chat, ghim gốc từ Codex, hai PC có cùng mã chat và xử lý khi chỉ một phần yêu cầu lưu trữ thành công.
- Thử đổi máy và kích hoạt nút Gửi cũ trong cùng một lượt xử lý giao diện. Với 16 lần chuyển máy liên tiếp trên trang thử độc lập, không lần nào nút cũ tạo yêu cầu gửi đến PC mới sau khi sửa. Khi quay về PC ban đầu, nội dung nháp vẫn đúng. Không gửi tin đến tài khoản thật.
- Hai máy chủ thử nghiệm có danh tính riêng, kết nối USB chuyển tiếp và Wi-Fi mô phỏng. Mở thêm một đường hầm Internet thật cho máy chủ thử có dữ liệu mẫu. Khi kết nối qua Internet, bảng chọn xác minh được PC Wi-Fi. Đổi sang Wi-Fi, bảng chọn xác minh lại PC Internet qua TLS mà vẫn giữ phiên chính. Đã đóng đường hầm thử và thu hồi quyền thử sau khi đo.
- Chuyển Android sang mạng tính phí. Số phiên xác minh qua Internet không tăng khi chỉ mở bảng chọn. Xác nhận thủ công một lần tạo đúng một lần kiểm tra. Thử trường hợp khóa không khớp, quyền bị thu hồi, máy chưa ghép và mạng thay đổi.
- Đặt giới hạn thử 1 MB. Tệp video khoảng 2,37 MB bị chặn trước khi tải. Ảnh khoảng 88 KB xem được khi còn đủ ngân sách và bị chặn khi còn khoảng 0,04 MB. Đã thấy cảnh báo sau mốc 80% và tạm dừng khi còn dưới 16.384 byte. USB vẫn hoạt động. Đổi giới hạn và khởi động lại vẫn giữ số đã dùng. Khi bàn phím số đang mở, vuốt bảng lên và lưu thành công mức 150 MB.
- Với khung chat thử dài 3 MiB và 20.000 byte còn lại trong tháng, lớp đọc dừng sau khối đầu tiên 8.192 byte. Đã kiểm tra dữ liệu chia thành các gói 113 byte và kết nối bị ngắt sau 9.001 byte. Đây là số byte lớp ứng dụng đọc, đường truyền có thể nhận trước một phần dữ liệu.
- Bộ đếm ước tính lưu lượng của ứng dụng. Chưa đối chiếu với hóa đơn SIM, thiết bị Android thật hoặc hai PC vật lý ở hai địa điểm khác nhau trong lần thử này. Ảnh minh họa công khai sử dụng dữ liệu mẫu.

## Phiên bản 1.6.0

- Chạy bộ xử lý Codex đi kèm ChatGPT trong gói Windows với thư mục cấu hình thử. Khi đường dẫn thực thi chỉ chứa thư mục hệ thống Windows, Umi Link vẫn chọn được bản đi kèm ứng dụng, khởi tạo giao thức và đọc 12 mô hình. Số mô hình tùy phiên bản trên từng máy.
- Một phiên Codex thật dùng dịch vụ mô hình giả lập chậm trên loopback. Sau tin đầu, ba tin bổ sung được phản hồi ở 15, 8 và 2 ms, tin hẹn được chấp nhận sau giờ đặt 397 ms khi lượt vẫn chạy. Đọc lại từ tiến trình thứ hai cho thấy đủ năm mã tin trên một mã lượt. Đây là phép đo cục bộ cho lượt do Umi Link mở, không đo độ trễ mạng Internet hoặc mô hình sản xuất.
- Cửa sổ WebView2 thử riêng nhận đúng thao tác Chuyển hướng qua Windows UI Automation. Các trường hợp khác tiêu đề, sai nội dung hoặc lượt đã dừng đều bị chặn. Chưa thử gửi vào một lượt đang chạy của ứng dụng Codex Desktop thật. Kết quả này phụ thuộc bố cục, ngôn ngữ và trạng thái cửa sổ Desktop.
- Android 15 trên máy ảo, WebView thật, APK đã ký và hai PC thử độc lập. Kiểm tra kết nối qua chuyển tiếp USB và Wi-Fi mô phỏng cục bộ với giao thức ghép thật. Chuyển về máy đầu có lại bản nháp riêng. Máy thứ hai không được dùng quyền Terminal của máy đầu. Đã lưu trữ cùng lúc hai chat, khôi phục một và xóa một chat trong kho. Đọc lại danh sách trên PC khớp kết quả.
- Chạm mở PNG, phóng 225%, kéo ảnh, rời ứng dụng và mở lại. Phát MP4, tua và xoay ngang. Tệp đúng 200.000.000 byte bị chặn. Đặt mạng Android ở chế độ tính phí, xác nhận chặn mặc định, bật ảnh riêng vẫn chặn video và yêu cầu xác nhận dung lượng video sau khi cho phép. Chưa đo cước mạng di động thật.
- Kiểm tra từ chối và duyệt lệnh Android một lần. Kết quả báo UID tiến trình cách ly. Kiểm tra chiều điện thoại gửi lệnh xem thời gian qua PowerShell trên Windows. Các kiểm thử phiên TLS bao gồm thu hồi quyền và phản hồi sai mã.
- Kiểm tra cài lại và gỡ bộ cài trong thư mục riêng, chặn khi ứng dụng còn chạy và bảo toàn tệp không thuộc gói. Kiểm tra giao diện khi báo bản mới, bỏ qua, xem lại và nhận bản tiếp theo. Các hình minh họa xuất từ dữ liệu mẫu.
- Không dùng dữ liệu chat cá nhân để thử xóa. Trên bản này chưa kiểm tra lại bằng Xiaomi hoặc Samsung thật, mạng di động thật hay chuyển giữa hai máy Windows ở hai địa điểm khác nhau.

## Đồng bộ và chuyển phiên của bản 1.5.1

- Trong một cuộc chat kiểm thử trên Codex Desktop, hai lần đọc sau tin mới đã dùng lại 17 dòng có sẵn. Dữ liệu JSON của hai phản hồi có tổng 1.392 byte so với 8.552 byte nếu lặp lại các dòng không đổi trong cùng cấu trúc phản hồi. Nội dung ghép lại trùng từng byte với trang tải đầy đủ. Đây là một mẫu dùng dữ liệu thử, chưa tính chi phí giao thức và mã hóa.
- Đo từ khi thay đổi tệp thử trên Windows cho tới khi PC phát tín hiệu. Trong 30 mẫu với chu kỳ kiểm tra 120 ms, trung vị là 63,7 ms và phân vị 95 là 110,6 ms. Phép đo không bao gồm mạng, thời gian Codex xử lý, ghi hội thoại thật hoặc vẽ lại màn hình Android.
- Dùng hai tiến trình Codex và máy chủ phản hồi thử trên loopback, không cần tài khoản thật. Hai lượt cơ bản cùng chế độ chỉ đọc kết thúc trong một chat. Sau đó tiến trình khác mở được đúng chat, đủ bốn tin và không có nhánh mới. Kiểm tra riêng việc ngừng đăng ký sự kiện cho thấy cần đóng phiên ghi riêng để giải phóng chat.
- Kiểm thử giao diện với sự kiện thay đổi, dấu **Xem cập nhật**, giữ vị trí cuộn, mất trạng thái, mở thanh bên và đường dẫn tới việc đang chặn nâng cấp. Phần giao diện Android của 1.5.1 được kiểm tra bằng trình duyệt có mô phỏng cảm ứng.

## Đối chiếu bản 1.5.0 trên thiết bị thật

- Cập nhật tại chỗ cả hai thiết bị. Trên một máy Xiaomi, gửi tin vào chat đã có trên PC, nhận đủ bảng 24 hàng, 6 cột. Đo chuyển động dọc 619 px trên 28 ô trùng và ngang khoảng 619 px trên 24 ô trùng. Khi vuốt ngược, bảng trở về đúng cột và thanh bên vẫn đóng. Trên Desktop, ô nhập còn chỉnh sửa được.
- Điện thoại đặt hai lịch thử. Đổi giờ và hủy một lịch từ Windows, quan sát danh sách Android thay đổi đúng theo. Đóng ứng dụng Android, xác minh không còn điện thoại kết nối. PC chuyển lịch còn lại trong giây đầu tiên sau giờ hẹn. Codex nhận một tin và trả lời một lần trong đúng chat.
- Xác nhận chữ ký danh mục, mã băm các tệp tải công khai, 41 tệp trong bản cài Windows và tình huống khôi phục khi cập nhật dở. Thiết bị cũ giữ thông tin ghép sau nâng cấp.

## Kiểm thử nền của bản 1.5.0

## Cùng hội thoại và hẹn gửi

- Gửi qua hàng đợi ở hai tiến trình Codex cục bộ đang mở cùng một kho hội thoại thử. Tách trường hợp chờ và đang chạy. Kiểm tra mã tin, số lần nhận, thứ tự và quyền giữ phiên của tiến trình ban đầu.
- Trên Codex Desktop thật, mở một cuộc trò chuyện thử riêng. Đã nhận được phản hồi cho tin đầu và tin hẹn gửi từ bộ chạy thử khi điện thoại giả lập đã rời luồng xử lý. Hai tin có cùng mã hội thoại, mỗi mã gửi chỉ xuất hiện một lần. Kiểm tra riêng tạo chat mới trên PC, nhận một lượt trả lời và xác nhận không có hội thoại cha.
- Kiểm tra lịch đặt từ một thiết bị, xem và sửa ở giao diện máy chủ, đọc lại trên thiết bị rồi hủy từ PC. Kiểm thử đơn vị bao gồm mã hóa trên Windows, giới hạn số lượng, thu hồi quyền, ngăn sửa nhầm thiết bị, thay đổi dự án, cập nhật cùng lúc, lỡ giờ và khởi động lại khi chưa có biên nhận.
- Kiểm thử giao diện bằng sự kiện chạm trên trình duyệt. Kéo dọc trên bảng và khối mã phải làm thay đổi vị trí cuộn của cuộc chat. Kéo ngang phải cuộn nội dung rộng và giữ thanh bên đóng. Kiểm tra bảng tùy chọn dài, đặt giờ, sửa, hủy và giữ bản nháp ở các chiều rộng 320, 393 và 430 px.
- Phiên Desktop đã mở giữ thiết lập phê duyệt và mô hình của nó. Kết quả thử không bảo đảm thời gian phản hồi của nhà cung cấp, không xác nhận mọi cấu hình Codex hoặc mọi phiên bản WebView của Android.

## Kiểm tra nền của bản 1.4.2

## Dung lượng trên Android và Windows

- Trên một điện thoại Xiaomi, gói thử độc lập đã tạo 25 MiB tệp tạm, một bản cập nhật đang tải và tùy chọn mẫu. Sau lần dọn tự động, giảm 26.214.400 byte và giữ nguyên tệp đang tải cùng tùy chọn. Dọn thủ công cũng loại bỏ đúng tệp tạm. Bộ thử không cần quyền quản lý tệp hay root.
- Trong Tải xuống, gói thử tạo năm tệp mẫu qua MediaStore. Chính sách giữ bản hiện tại, bản mới hơn và tệp khác tên. Bản cũ và bản trùng đã được dọn đúng lúc. Sau thử nghiệm không còn tệp mẫu và đã gỡ gói thử.
- Kiểm thử Java dùng thư mục tạm để đối chiếu ngay tại mốc 24 MiB và vượt một byte. Kiểm tra thêm đường dẫn liên kết, tệp dở, tệp đang tải, quyền sở hữu, tên tệp, loại tệp và phiên bản. Trình duyệt kiểm tra màn hình dọn bộ nhớ, số đo bằng 0, thiếu số tổng, lỗi đọc và bản nháp giữa các cuộc trò chuyện.
- Windows chỉ thu hồi sớm gói tạm có danh mục ký hợp lệ, phiên bản đã cài hoặc cũ hơn và ZIP không còn bị bộ cài giữ. Kiểm tra trạng thái đang cài, sai chữ ký và tệp siêu dữ liệu quá lớn.

## Kiểm thử nền của bản 1.4.1

Các kết quả dưới đây dùng dữ liệu mẫu hoặc đã bỏ thông tin nhận dạng. Không kèm địa chỉ máy thật, mã ghép, tên miền phiên, thông tin tài khoản hay ảnh chụp hội thoại cá nhân.

## Mã tải Android trên PC

Hai kiểm thử bổ sung dùng ảnh chụp mã QR thật từ **Tổng quan** và **Thiết bị** trong Edge ở 850 × 590 và 1216 × 810 px. Đã kiểm tra giao diện sáng khi tạm dừng và giao diện tối khi có điện thoại kết nối bằng dữ liệu mẫu. Cả bốn ảnh đều giải mã đúng [địa chỉ APK](https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink.apk). Nút sao chép gửi cùng liên kết. Xem và đóng mã không yêu cầu ghép thiết bị, bật mạng hay thay đổi cài đặt.

## Kiểm tra nền của bản 1.4.0

Các phép đo trên điện thoại và mạng dưới đây được thực hiện với bản 1.4.0. Bộ kiểm thử tự động của 1.4.1 bổ sung hai trường hợp QR tải Android vào 46 kiểm thử giao diện bên dưới.

| Phạm vi | Cách kiểm tra | Kết quả |
| --- | --- | --- |
| Windows | .NET 10, gồm đọc lịch sử, quyền thư mục, câu hỏi, chế độ suy luận, giao thức TLS, khóa Internet, cập nhật và thu hồi | 112 kiểm thử đạt |
| Giao diện | Edge chạy bằng Playwright. Kiểm tra chế độ điện thoại có chiều rộng 320, 360, 393, 430 px và các cỡ cửa sổ PC | 46 kiểm thử đạt |
| Ghép mã 6 số | Cài bản thử Android riêng không cấp quyền thông báo, dùng cùng mạng với PC Ethernet. Ghép với hồ sơ PC trống và xác nhận PC trước | Đã kết nối Wi-Fi. Quyền Internet và nguồn đều tắt |
| Ghép QR | Đọc ảnh QR thật từ ứng dụng Android bằng jsQR cục bộ, xác nhận trên điện thoại trước. Kiểm tra thêm bộ đọc ảnh trong giao diện PC | Mã đối chiếu trên hai máy khớp. Chỉ lưu cặp sau hai xác nhận |
| Từ chối và thu hồi | Từ chối ở PC trên thiết bị thật, hủy ghép sau khi đã kết nối, hủy khi đang đợi phía còn lại trong kiểm thử TLS | Không lưu máy bị từ chối. Phiên đã bị thu hồi ngắt kết nối |
| Nâng cấp tại chỗ | Bản kiểm tra có cùng chữ ký Android, cấu hình Windows hiện có và máy đã ghép từ 1.3. Thử kết nối trực tiếp rồi chuyển riêng qua Internet | Nhận khóa mới, đồng bộ địa chỉ mã hóa, mở phiên qua đường hầm và trở về Tự động |
| Đường hầm | Dùng TLS qua loopback với kho danh tính tạm. Kiểm tra máy chưa đăng ký, khóa khác, thử thách sai, thu hồi trong khi bắt tay, giới hạn gói tin và xác nhận lưu khóa cục bộ | Không cấp phiên khi thiếu bước xác thực. Khóa không được chuyển cho máy từ xa |
| Cập nhật | Danh mục tự tạo bằng khóa thử, chữ ký và dữ liệu không khớp, bộ chuyển hướng, mã phiên bản, ZIP, tệp đang bị khóa và thay APK | Chặn gói khác, khôi phục khi thay tệp không thành công, giữ tệp không thuộc bản cài |
| Camera Windows | Luồng camera mô phỏng, từ chối cấp quyền, ngừng khi ẩn, đọc ảnh QR trong bộ kiểm tra trình duyệt | Không bật trước khi người dùng bấm. Không yêu cầu âm thanh |
| Quyền nguồn | Bộ thực thi giả, đồng hồ kiểm thử và kết nối TLS. Kiểm tra xác thực, hủy lệnh, mất phiên, thu hồi và hết hạn | Không gọi lệnh nguồn thật trong bộ kiểm thử |
| Phụ thuộc | Kiểm tra danh sách phụ thuộc trực tiếp và gián tiếp của ứng dụng Windows bằng NuGet và các gói npm bằng npm audit | Không ghi nhận cảnh báo đã biết tại thời điểm kiểm tra |

## Độ trễ trên mạng nội bộ

Đo thời gian khứ hồi của gói tin ứng dụng sau khi ghép, 60 mẫu mỗi lượt. Hai cách ghép đều truyền qua cùng loại kết nối Wi-Fi sau khi hoàn tất.

| Lượt | Trung vị | P95 | Cao nhất |
| --- | ---: | ---: | ---: |
| Sau khi nhập mã | 4,59 ms | 12,97 ms | 200,18 ms |
| Sau khi đọc QR | 4,18 ms | 8,33 ms | 253,88 ms |

Trong lần kiểm tra nâng cấp trước phát hành, với 60 mẫu mỗi đường truyền, USB có trung vị 3,09 ms và P95 7,44 ms. Chọn riêng Internet qua đường hầm cho trung vị 78,3 ms và P95 232 ms. Điện thoại dùng Wi-Fi có Internet trong phép đo này, chưa thử mạng di động.

Đây là số đo trong một môi trường thử nghiệm. Có những mẫu trễ cao. Kết quả không biểu thị thời gian sinh câu trả lời Codex, độ trễ video hoặc cam kết về tốc độ Internet.

## Giới hạn

Bản thử chạy trên điện thoại Android thật. Chưa thử trên mọi dòng máy, chưa dùng camera laptop vật lý để quét trong phép thử tự động và chưa cấp quyền root. Đo bằng luồng camera giả không xác nhận trình điều khiển của một webcam cụ thể. Khả năng giữ kết nối nền còn phụ thuộc chính sách pin của nhà sản xuất. Không tự cấp quyền hoặc bỏ qua hộp xác thực hệ thống.

Kiểm thử hành vi bảo vệ và quét phụ thuộc không thay thế kiểm định bảo mật độc lập. Xem thêm [phạm vi bảo vệ](../SECURITY.md) và [hướng dẫn sử dụng](HUONG-DAN.md).

## Chạy lại

Từ mã nguồn của đúng phiên bản, chuẩn bị các công cụ trong [README](../README.md#dành-cho-người-phát-triển). Chạy `npm ci --ignore-scripts`, `npm run build`, `dotnet restore tests/UmiLink.Tests.csproj --locked-mode`, `dotnet test tests/UmiLink.Tests.csproj -c Release --no-restore` và `npm test`. Không cần gắn điện thoại để chạy các bộ kiểm thử tự động. Dùng **Kết nối → Đo tốc độ** trên điện thoại để kiểm tra mạng của bạn.

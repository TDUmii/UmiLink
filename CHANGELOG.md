# Lịch sử phiên bản

## 1.17.1 · 02/01/2027

- Sửa lỗi bàn phím Android đang dự đoán chữ làm biến mất gợi ý `/` và `@`. Bạn có thể chọn ngay khi chữ còn được gạch chân. Phím Enter trong lúc soạn chữ vẫn dành cho bàn phím.
- Khi chọn một gợi ý, Umi Link kết thúc từ đang soạn trước khi chèn mục mới để tránh bàn phím khôi phục bộ lọc cũ.
- Trên Windows, giữ kết quả đọc thông số PC trong 800 mili giây kể từ lúc lấy xong để tránh đọc liên tiếp khi máy đang bận.

## 1.17.0 · 02/01/2027

- Android báo **Codex đã làm xong** khi có kết quả mới. Chạm để tới đúng hội thoại. Có thể tắt riêng thông báo hoàn tất và thông báo cần phản hồi.
- Gõ `/` để chọn lệnh nhanh hoặc mẫu yêu cầu. Gõ `@` để tìm tệp, thư mục của dự án, kỹ năng và ứng dụng hoặc tiện ích Codex đang bật trên PC. Có thể mở hai danh sách bằng nút **+**.
- Windows và Android kiểm tra phiên bản khi mở lại ứng dụng và sau mỗi 2 giờ trong khi chạy. Có thể xem, để sau hoặc bỏ qua một phiên bản. Ứng dụng chỉ tải và cài khi bạn chọn.

## 1.16.1 · 01/01/2027

- Viết lại hướng dẫn cài từ đầu bằng tài khoản riêng. Có hình trước và sau khi cấp Internet, cách thử bằng 4G/5G và cách thu hồi quyền khi đổi điện thoại.
- Kiểm tra danh sách tệp và đối chiếu APK, biểu tượng, tài liệu, ảnh minh họa trước khi tạo bộ cài và ký bản cập nhật. Chặn thêm các dấu hiệu chứa dữ liệu cá nhân khi xuất mã nguồn.
- Thêm kiểm thử hai hồ sơ trống, ghép cục bộ, lưu khóa, kết nối lại sau khi mở ứng dụng và thu hồi quyền. Bổ sung phép thử cài đặt thủ công trên máy Windows tạm thời.

## 1.16.0 · 01/01/2027

- Thêm **Ưu tiên Codex Desktop** trong **Tổng quan** trên Windows. Khi bật, tin gửi tay vào chat rảnh, chat mới và chat song song được ưu tiên mở trong Codex trên PC để bạn tiếp tục dùng cùng chat ở cả hai máy. Cửa sổ Codex có thể hiện lên.
- Chọn **Trên PC** hoặc **Chạy nền** ngay phía trên ô nhập. Umi Link nhớ lựa chọn riêng cho từng PC. Nếu Desktop không nhận tin, Umi Link kiểm tra lại đúng tin trong hàng đợi trước khi chạy nền. Lịch hẹn vẫn chạy nền.
- Nếu Codex báo **Đang mở trong ứng dụng khác** vì Umi Link đang xử lý, trên Windows có thể chọn **Mở khi xong** hoặc **Dừng và mở ngay**. Hủy mở khi xong vẫn giữ công việc đang chạy. Không gửi lại tin hoặc tự tạo nhánh khi chuyển.

## 1.15.1 · 01/01/2027

- Khôi phục đúng chat mới khi mạng mất lâu và PC xác nhận sau khi ô soạn tin đã hết thời gian chờ. Nếu bạn đã chuyển chat hoặc đang viết tiếp, chọn **PC đã nhận tin · Mở chat** để xem kết quả và giữ bản nháp.
- Khi chờ xác nhận câu trả lời, điện thoại chỉ hiện một trạng thái kết nối lại. Khi có mạng, ứng dụng kiểm tra lần trả lời trước rồi mới cho gửi tiếp nếu chưa xác định được kết quả.

## 1.15.0 · 01/01/2027

- Điện thoại tự tìm lại PC khi đổi Wi-Fi và mạng di động, khi kết nối ngừng nhận dữ liệu hoặc khi quá trình kết nối bị treo. **Thử lại ngay** có thể hủy lần thử đang kẹt.
- Khi mất xác nhận cho một tin nhắn hoặc câu trả lời, điện thoại hỏi lại kết quả theo mã lần gửi. Nếu chưa đối chiếu được, ứng dụng giữ nội dung để bạn kiểm tra. Tin và câu trả lời không tự gửi lần hai.
- Trên Android có **Toàn quyền Codex**, khi chat đang bận, **Chat song song** mở chat khác trong cùng dự án và kế thừa lịch sử đến lượt đã hoàn tất gần nhất. **Bổ sung** giữ tin ở chat đang chạy. Ứng dụng nhớ lựa chọn cho từng PC. Các lịch đã hẹn vẫn chạy ở chat ban đầu.

## 1.14.1 · 31/12/2026

- Khi PC mở lại hoặc điện thoại tự đổi từ Wi-Fi sang USB, ô Yoga Book đọc trạng thái trên kết nối mới và bỏ phản hồi cũ. Ứng dụng không tự lặp lại lệnh cho ngủ.
- Nếu tin nhắn, tin hẹn đang lưu hoặc câu trả lời đang chờ PC xác nhận, Android tạm giữ đường truyền hiện tại trước khi tự chuyển sang đường ưu tiên. Những tin mới vẫn được gửi ngay trên đường đang dùng.

## 1.14.0 · 31/12/2026

- Gỡ điều khiển màn hình cả hai chiều, Terminal và kiểm tra root. Android không còn dịch vụ chiếu hoặc Trợ năng. Giữ phần xem kết quả lệnh của Codex và chụp nhanh chỉ lưu trên PC.
- Cắm đồng thời một điện thoại và một Yoga Book. Umi Link tách đường USB của Codex khỏi thiết bị chạy Yoga Panel, chỉ cài APK lên điện thoại và kiểm tra lại Yoga Book đã liên kết trước khi cho ngủ.
- Xử lý đồng thời tin nhắn ở các chat khác nhau. Trong cùng chat, tin nối tiếp vẫn theo thứ tự. Giảm thời gian chờ mở lượt, giữ phiên khi Codex nhận tin trước khi báo bắt đầu và dành chỗ trên đường truyền cho tin gửi, câu trả lời, yêu cầu dừng.
- Giảm kiểm tra nền khi không có lịch. Khi có lịch mới, PC tính lại thời gian chờ ngay. Tổng quan có nút mở hội thoại và bảng thiết bị có năm quyền.

## 1.13.0 · 30/12/2026

- Trên điện thoại, mở **Kết nối** hoặc **Nguồn PC** để kiểm tra Yoga Book đang thức hay đã ngủ. Bấm **Cho ngủ** và xác thực trên Android. PC tiếp tục chạy, kể cả khi đang có tác vụ Codex.
- Liên kết Lenovo Yoga Book YB1-X90F một lần trong **Tổng quan → Cáp USB → Tùy chọn USB** trên Windows. Máy tính bảng không cần cài ứng dụng. Điện thoại có thể dùng Internet nếu đã đăng ký từ trước.
- Chỉ gửi lệnh ngủ cho đúng máy đã chọn. Đọc lại trạng thái sau khi gửi. Không đánh thức máy đang ngủ, không gửi bù sau khi mất kết nối và không chuyển lệnh sang thiết bị USB khác.

## 1.12.0 · 30/12/2026

- Trên điện thoại, **Theo dõi PC** mặc định tiết kiệm pin. Cập nhật sau mỗi 4 giây, giảm chuyển động và cho phép Android tắt màn hình theo hẹn giờ. Có thể giữ sáng riêng khi toàn màn hình.
- Kéo thả, đổi cỡ, thêm hoặc ẩn từng ô. Lưu lưới dọc và ngang riêng cho từng PC, hoàn tác hoặc khôi phục mặc định.
- Xem tên bài, nghệ sĩ và tiến độ từ Windows qua Wi-Fi nội bộ hoặc USB. Chạm vào bài hát để xem tên đầy đủ, chọn Đĩa than, Băng cassette, Cột nhịp hoặc Chữ lớn. Tắt chia sẻ tên bài trong **Cài đặt** trên PC.
- Loa, mic và chụp màn hình dùng biểu tượng. Có thể tách thành ba ô để di chuyển và đổi cỡ độc lập. Đã bỏ chữ trạng thái và thanh kéo âm lượng khỏi trang Theo dõi. Các quyền vẫn được kiểm tra riêng.

## 1.11.1 · 30/12/2026

- **Thiết bị** trên Windows căn thẳng biểu tượng, tên quyền và công tắc của từng điện thoại. Bảng có bốn cột ở cửa sổ rộng, hai cột khi thu hẹp. Trạng thái đăng ký xác thực nguồn nằm cạnh tên máy.
- **Chạy trên Android** có vị trí riêng cạnh **Terminal** và được làm mờ khi chưa thể dùng. Giữ nguyên các quyền đã cấp.
- **Màn hình PC** trên Android đọc lại pin sau khi chuyển hướng màn hình. Mức pin hợp lệ gần nhất được giữ nếu một sự kiện tạm thời thiếu số liệu.

## 1.11.0 · 30/12/2026

- Thêm **Màn hình PC** trong **Kết nối** và **Theo dõi PC** trên Android. Dùng Wi-Fi nội bộ hoặc USB để xem, nhấp chuột, cuộn, kéo thả và nhập chữ. Có hai mức Nhẹ và Nét, thu phóng hai ngón, xoay ngang và đổi màn hình.
- Quyền **Màn hình PC** mặc định tắt, cấp riêng trên Windows cho từng điện thoại. Khi chia sẻ, PC hiện tên máy và nút **Dừng**. Phiên dừng khi ứng dụng xuống nền, khóa PC, thu hồi quyền, mất kết nối hoặc sau 15 phút. Không hỗ trợ điều khiển qua Internet.
- Trong hội thoại, bỏ thẻ ảnh và video có đường dẫn ngoài phạm vi chia sẻ, kể cả thẻ do bản cũ tạo. Vẫn giữ thư mục ảnh chụp của Windows riêng tư. Cập nhật cả Windows và Android để dùng đủ tính năng.

## 1.10.2 · 30/12/2026

- **Theo dõi PC** cho phép bật hoặc tắt mic bằng một chạm sau khi cấp quyền âm thanh. Ở chế độ toàn màn hình, góc phải hiện pin và trạng thái sạc của chính điện thoại.
- **Chụp** lưu một ảnh PNG của toàn bộ màn hình Windows vào **Screenshots** trên PC. Cấp quyền **Chụp màn hình PC** cho từng điện thoại một lần. Umi Link chỉ gửi lại kết quả lưu ảnh.
- Tin gửi tay từ Umi Link cũng đánh thức chat rảnh trên PC. Trong một chat đang chạy, PC kiểm tra lại tin đầu khi Desktop chưa hiện nút **Chuyển hướng**, khi bạn đang gõ hoặc khi câu hỏi vừa đóng. Các chat khác vẫn chạy độc lập.
- Khi một chat có câu hỏi, điện thoại phân biệt tin đang chờ với câu trả lời. Có thể chọn **Chuyển hướng → Chuyển hướng ngay** cho tin đầu đủ điều kiện. Umi Link dùng đúng tin đã xếp hàng và giữ nguyên câu hỏi.
- Khi biểu mẫu Codex nằm sau một cửa sổ khác, chọn đáp án có sẵn rồi chạm **Vẫn gửi lựa chọn** nếu đồng ý để Codex hiện lên trước. App không tự chọn, tự bỏ qua hoặc tự chuyển chat. Cập nhật cả Windows và Android để dùng các nút mới.

## 1.10.1 · 30/12/2026

- Sửa lỗi hẹn nhiều chat cùng giờ nhưng chỉ chat đang mở nhận tin. Windows chuyển tin theo từng chat và tự đánh thức các chat đang rảnh dưới nền. Bạn có thể để Umi Link ở khay hệ thống.
- Khi Codex Desktop đang xử lý một lượt và chưa thể chuyển hướng, tin hẹn vẫn ở đúng hàng đợi để Codex nhận sau lượt đó. Umi Link không tự mở cửa sổ, đổi chat hoặc gửi lại nội dung.
- Chỉ xóa lịch khi có xác nhận đúng mã tin. Bản sửa nằm trên Windows. Điện thoại đang dùng 1.10.0 có thể tiếp tục đặt lịch như cũ.

## 1.10.0 · 30/12/2026

- **Theo dõi PC** ngay trong ứng dụng Android. Xem CPU, RAM, lưu lượng mạng, ổ hệ thống, pin, hạn mức Codex và giờ hồi. Có toàn màn hình ngang hoặc dọc, tự ngừng cập nhật khi ẩn.
- **Giao diện Theo dõi** trên Windows có năm kiểu, sáu bảng màu, tùy chỉnh RGB và HEX, xem trước và áp dụng cho các điện thoại đang kết nối.
- **Âm thanh PC** là quyền riêng cho từng điện thoại. Chỉnh âm lượng, bật hoặc tắt loa và mic mặc định. Yêu cầu xác nhận khi bật mic. Không thu hay gửi âm thanh.
- **Dùng từ xa** trên PC mới hướng dẫn ghép cục bộ, cấp Internet và xác minh đường truyền. Giữ cấu hình tên miền hiện có. Tự mở lại đường hầm khi Umi Link khởi động nếu đã kích hoạt.
- Bộ đọc thông số Windows bằng Rust được đóng gói sẵn. Giữ lịch sử biểu đồ trong RAM, yêu cầu cho phép riêng trên mạng tính phí.

## 1.9.2 · 30/12/2026

- Sửa việc tìm PC qua Wi-Fi sau thời gian chờ hoặc khi vừa chuyển từ cáp. PC duy trì tín hiệu tìm máy kể cả khi không có điện thoại trả lời. Tự khôi phục khi thay đổi mạng.
- Bao gồm bản sửa nhận lại cáp của 1.9.1. Các thay đổi đường truyền nằm ở Windows. Nên cập nhật cả hai thiết bị để dùng đầy đủ tính năng.

## 1.9.1 · Bản thử ngày 30/12/2026

- Sửa lỗi PC có thể ngừng nhận lại kết nối cáp sau khi dùng Wi-Fi hoặc thử Internet. Chế độ Tự động có thể trở về USB khi cáp sẵn sàng. Cập nhật bản Windows để nhận thay đổi này.
- PC tiếp tục kiểm tra cài đặt USB, trạng thái tạm dừng và danh tính của điện thoại khi kết nối lại.

## 1.9.0 · 30/12/2026

- Kéo thanh suy luận, chạm ⚡ hoặc ∞ để điều chỉnh. Thả tay để lưu. Chạm ngoài bảng hoặc bấm Quay lại để đóng. Ba lớp hạt sáng di chuyển trên thanh Ultra và Persistent, dừng khi khuất hoặc bật giảm chuyển động.
- Có thể mở danh sách mô hình ngay sau khi chỉnh mức. Kết quả đồng bộ của thao tác trước không đóng danh sách. Với lượt do Umi Link mở, phiên Codex hỗ trợ đổi mô hình sẽ nhận cấu hình mới từ bước tiếp theo.
- Sửa lỗi câu trả lời tự viết chỉ hiện trong ô trên PC. Umi Link kiểm tra nội dung, gửi một lần và giữ nháp khi chưa có xác nhận.
- Thêm **Quyền trên PC** cho từng điện thoại. Tạm tắt và bật lại quyền đã cấp ngay trên Android. Quyền mới cần người dùng duyệt ở máy tính.
- Hiện giờ hồi 5 giờ và tuần của từng tài khoản Cockpit, kèm thời gian còn lại. Khi thiếu dữ liệu, bảng ghi rõ mốc nào chưa có.
- Máy Windows đã ghép có thể khởi động ngay ở khay hệ thống. Nhận tin, lịch hẹn hoặc yêu cầu trên điện thoại không tự gọi cửa sổ lên trước. Thao tác cần bộ điều khiển Desktop chờ đúng chat hiện ở trước hoặc báo chưa thực hiện.
- Căn lại màn hình, viền và bàn phím trong hình minh họa laptop và điện thoại.

## 1.8.0 · 29/12/2026

### Chỉnh Codex ngay trong chat

- Chạm tên mô hình ở đầu màn hình để đổi. Kéo thanh suy luận cạnh ô soạn tin, bật **⚡ Fast** hoặc **∞ Liên tục** khi mô hình hỗ trợ. Có thể chỉnh lúc Codex đang làm việc.
- Lượt do Umi Link mở nhắm đúng mã lượt. Với chat Desktop, ứng dụng đọc lại bộ chọn trên PC trước khi báo đã đồng bộ. Bước đang xử lý có thể vẫn dùng cấu hình cũ.
- Khi bạn gửi thêm, Umi Link ưu tiên bổ sung vào lượt hiện hành. Nếu Codex chưa nhận ngay, tin đã vào hàng đợi sẽ được giữ trong chat gốc và có trạng thái riêng.

### Quản lý 50 chat dưới nền

- Sau khi PC xác nhận, bạn có thể rời màn hình hoặc mất kết nối. Chạm **Tác vụ nền** để xem tiến độ, dừng những mục chưa bắt đầu và xem lý do từng mục cần kiểm tra.
- Có tùy chọn **Báo khi xong** cho mỗi nhóm xóa khi Android giữ kết nối nền. Chạm thông báo để xem kết quả. Không hiện tên chat.
- PC đối chiếu kết quả còn thiếu bằng thao tác chỉ đọc. Khi khởi động lại, không tự phát lại lệnh xóa.

Cập nhật cả Windows và Android. Chức năng cơ bản không yêu cầu root, gỡ lỗi USB hoặc Trợ năng. Chat do Codex Desktop giữ cần quyền **Toàn quyền Codex** của điện thoại trên PC và cửa sổ Codex tương thích. Nếu xuất hiện xác nhận đặc biệt trên PC, hãy đọc kỹ trước khi quyết định.

## 1.7.1 · 29/12/2026

- Tự xóa lịch ngay khi Codex xác nhận đã nhận tin hoặc đã bổ sung vào lượt đang chạy. Cập nhật số đếm và danh sách đang mở trên cả PC lẫn điện thoại. Nội dung trong cuộc trò chuyện vẫn nguyên vẹn.
- Dọn các lịch đã gửi thành công từ phiên bản cũ khi mở Umi Link trên PC. Android cũng ẩn các lịch này khi kết nối với PC chưa nâng cấp.
- Hiện xác nhận ngắn trong ứng dụng, kể cả khi điện thoại kết nối lại. Vẫn giữ những tin đang chờ, lỡ hẹn, bị chặn hoặc chưa rõ kết quả để người dùng xử lý.
- Nhận diện nút chuyển hướng trong hàng đợi trên giao diện Codex Desktop mới. Đối chiếu mã tin với lịch sử của đúng cuộc trò chuyện để xác nhận sớm hơn.

## 1.7.0 · 29/12/2026

- Nhấn giữ để ghim hoặc bỏ ghim hội thoại riêng cho từng PC. Có thể ghim chat trong chế độ cơ bản. Ghim trong Umi Link không sửa cấu hình của Codex Desktop.
- Hiển thị máy đã xác minh qua USB, Wi-Fi hoặc Internet ngay trong bảng chọn PC. Kiểm tra từ xa trên mạng tính phí chỉ thực hiện sau khi người dùng xác nhận. Tách lần kiểm tra khỏi phiên chat chính.
- Vô hiệu hóa ô soạn tin cũ ngay khi đổi PC. Những lệnh chờ xử lý từ phiên cũ không thể gửi tiếp sang PC vừa chọn.
- Android ước tính dữ liệu gửi và nhận trên các mạng tính phí. Có thể đặt ngân sách tháng dùng chung, xem cảnh báo trong ứng dụng ở 80% và tạm dừng đường truyền tính phí khi gần hết. Có thể kiểm tra và điều chỉnh ngay khi chưa kết nối.
- Bổ sung kiểm tra dung lượng trước khi tải tệp, gửi ảnh, dùng đường hầm hoặc tải bản cập nhật. Giữ quyền cho phép ảnh và video độc lập với ngân sách.

## 1.6.0 · 29/12/2026

- Windows có bộ cài cho tài khoản hiện tại, lối tắt, gỡ cài đặt và thông báo bản mới. Có thể bỏ qua từng phiên bản hoặc kiểm tra thủ công. Gói ZIP tiếp tục phục vụ cập nhật trong ứng dụng.
- Tìm bộ xử lý Codex trong gói ChatGPT đã đăng ký trên Windows trước khi thử bản cài riêng. Ưu tiên hạn mức Cockpit, dùng số liệu cá nhân từ Codex khi không có mẫu tổng hợp.
- Android cho chọn giữa các PC đã ghép, đặt tên riêng, nhớ đường truyền cho từng máy và quét PC ở gần khi đang dùng Internet.
- Gửi thêm hướng dẫn vào lượt đang chạy. Thanh bên đánh dấu các chat đang hoạt động. Lịch hẹn giữ kết quả, phân biệt tin lỡ giờ, tin đang chờ và tin đã được Codex xác nhận.
- Nhấn giữ để quản lý một hoặc nhiều chat, gồm lưu trữ, khôi phục và xóa có xác nhận. Bỏ qua chat đang chạy hoặc đã thay đổi.
- Mở ảnh và video dưới 200 MB theo yêu cầu. Android xóa bản xem tạm khi rời ứng dụng và mặc định chặn mạng di động, VPN hoặc mạng tính phí.
- Terminal hai chiều có quyền riêng cho từng điện thoại. Máy nhận phải duyệt từng lệnh. Chặn nâng quyền khi chạy PowerShell, dùng tiến trình cách ly trên Android.

## 1.5.1 · 29/12/2026

- Khi đang đọc một hội thoại, PC báo cho ứng dụng ngay khi lịch sử thay đổi. Điện thoại dùng lại phần tin đã có, giảm số lần hỏi PC khi chat đang yên.
- Nếu bạn đang đọc tin cũ, **Xem cập nhật** đưa bạn xuống phần mới. Vị trí đọc được giữ cho đến khi bạn chọn xem.
- Ở chế độ cơ bản, Umi Link đóng phiên ghi riêng sau mỗi lượt để Codex Desktop có thể tiếp tục đúng chat. Lịch hẹn đợi lượt cơ bản kết thúc và vẫn áp dụng giới hạn trễ 15 phút.
- Khi cập nhật Windows bị chặn, nút trong bảng cập nhật đưa tới yêu cầu cần phản hồi, hội thoại đang chạy, phiên chiếu hoặc lệnh nguồn liên quan.

## 1.5.0 · 29/12/2026

- Tiếp tục đúng cuộc trò chuyện trong Codex Desktop từ Android. Khi Codex bận, tin nằm trong hàng đợi của cuộc trò chuyện đó. Đã bỏ bước chọn nhánh và bước xác nhận dừng phiên PC.
- Trên Windows, vào **Thiết bị → Toàn quyền Codex** để cấp riêng cho từng điện thoại tin cậy. Khi đã bật, thiết bị dùng quyền của Codex Desktop. Cài đặt ban đầu của điện thoại mới vẫn là chế độ cơ bản.
- **Hẹn gửi** cho phép chọn thời điểm, sửa và hủy tin văn bản. Windows lưu lịch đã mã hóa và có thể gửi khi điện thoại ngoại tuyến. PC quản lý tất cả lịch, mỗi điện thoại chỉ thấy lịch do chính nó tạo.
- Vuốt dọc ngay trên bảng và khối mã để cuộn hội thoại. Kéo ngang để đọc các cột hoặc dòng dài. Tinh gọn ô nhập, thanh bên và các bảng tùy chọn cho màn hình nhỏ.

## 1.4.2 · 29/12/2026

- **Cài đặt → Bộ nhớ tạm** hiển thị lượng tệp tạm và tổng dung lượng Umi Link khi Android cung cấp số đo. Kiểm tra khi mở app và mỗi 6 giờ trong phiên. Tự dọn nếu tệp tạm vượt 24 MB.
- Bản nháp Android chỉ ở trong RAM. Chuyển cuộc trò chuyện hoặc dọn cache vẫn giữ bản nháp trong phiên. Lịch sử hội thoại nằm trên PC.
- Trên Android 10 trở lên, bộ cập nhật dọn APK cũ do chính Umi Link tạo. Giữ bản mới, tệp đang tải và tệp của ứng dụng khác.
- Windows tự thu hồi gói cập nhật đã cài sau khi ứng dụng mở lại.

## 1.4.1 · 29/12/2026

- Trên Windows, chọn **Tải app Android** ở **Tổng quan** hoặc **Thiết bị** để hiện mã QR tải thẳng APK mới nhất từ GitHub. Có thể sao chép cùng liên kết.
- Xem mã tải khi đang tạm dừng hoặc đang kết nối điện thoại khác. Mã không chứa địa chỉ PC hay thông tin ghép. Chọn **Bắt đầu ghép** sau khi cài để mở phiên ghép riêng.

## 1.4.0 · 29/12/2026

- Ghép máy qua mã 6 số hoặc QR hiển thị trên Android. PC có thể quét bằng camera hoặc chọn ảnh cục bộ. Cần đối chiếu và xác nhận ở cả hai máy.
- Từ xa yêu cầu chứng chỉ hai bên, quyền cho từng thiết bị và xác thực bằng khóa cấp trong phiên nội bộ. Mặc định không có quyền Internet hoặc nguồn với thiết bị mới. Sau khi nâng cấp từ 1.3, kết nối cục bộ một lần để nhận khóa.
- Cập nhật trên PC và Android qua GitHub Releases, kiểm tra chữ ký và SHA-256. Bản Windows tự chứa .NET 10 LTS. Bản Android kiểm tra mã gói, phiên bản và chứng chỉ trước khi lưu APK.
- Chat trên bản cài mới không hỏi quyền thông báo hoặc Trợ năng. Có công tắc kết nối nền, khóa ứng dụng bằng xác thực Android, trạng thái pin và kiểm tra root tùy chọn chỉ đọc.
- Thu hồi quyền ngắt phiên tương ứng, ẩn địa chỉ Internet theo mặc định và chỉ quảng bá tên PC khi mở ghép. Đóng camera khi dừng quét hoặc ẩn cửa sổ.

## 1.3.0 · 29/12/2026

- Kết nối khi ở xa bằng đường hầm xuất phát từ PC. Mở Umi Link để tự kết nối, thu xuống khay để duy trì, thoát để dừng. Thêm lựa chọn địa chỉ nhanh và tên miền riêng.
- Tách quyền **Internet** và **Nguồn PC** theo từng điện thoại. Chỉ ghép và đăng ký khóa qua USB hoặc Wi-Fi. Thiết bị đã ghép trước khi cập nhật chưa có hai quyền mới cho tới khi cấp trên PC.
- Tìm lại địa chỉ mới qua bản tin mã hóa riêng cho từng thiết bị. Giữ xác thực TLS giữa PC và Android bên trong đường hầm.
- Thêm khóa máy, ngủ, khởi động lại và tắt máy. Android xác thực trước khi ký từng yêu cầu. Có thể hủy trong 5, 15 hoặc 30 giây tùy lệnh. Hủy khi phát hiện mất phiên hoặc thu hồi quyền.
- Đổi biểu tượng Windows, Android và thông báo. Đưa nút nguồn xuống cuối thanh bên, gom các đường truyền vào một hàng và rút gọn phần chữ phụ.
- Cập nhật cả hai đầu để dùng tính năng mới. Không thay đổi cấu hình khởi động Windows hoặc tài khoản Codex.

## 1.2.0 · 29/12/2026

- Vuốt sang phải từ vùng đọc chat để mở thanh bên. Vuốt sang trái để đóng. Giữ riêng thao tác gõ, chọn chữ, xem bảng và khối mã.
- Bỏ phần xem và điều khiển cửa sổ PC trên điện thoại, kèm bộ chụp và mã hóa hình trên Windows. Giữ chat, hạn mức Cockpit, mức Liên tục, Fast, chi tiết lệnh và tính năng xem, điều khiển Android từ Windows.
- Thêm **Cần phản hồi** cho các dự án. Chọn đáp án, tự viết, trả lời nhiều câu, bỏ qua có xác nhận hoặc quyết định cho phép một lần theo quyền thư mục. Kiểm tra yêu cầu và trạng thái kết nối trước khi gửi.
- Nhận biểu mẫu đang mở từ Codex Desktop khi bật đồng bộ và quyền tương ứng. Nếu người dùng đang gõ trên PC hoặc nội dung thay đổi, ứng dụng không gửi thay.
- Khi kết nối, Android chỉ báo câu hỏi và yêu cầu xác nhận chưa trả lời. Chạm để mở đúng biểu mẫu. Nội dung người dùng không xuất hiện trong thông báo. Có công tắc tắt và nút ngắt kết nối nền.
- Cập nhật cả PC và Android. Ứng dụng dùng lại thông tin ghép đôi hiện có và không thay đổi cấu hình Codex chung.

## 1.1.1 · 28/12/2026

- Khắc phục việc quay về chat mới khi Umi Link trên Windows khởi động lại và danh sách dự án Codex chưa tải xong.
- Giữ đúng chat, mức suy luận, tốc độ và bản nháp trong phiên điện thoại. Tách bản nháp theo PC, tránh chuyển nội dung sang thư mục khác nếu quyền thay đổi.
- Giữ các tính năng 1.1.0, gồm Liên tục, Fast và xem chi tiết lệnh trong chat. Cập nhật cả Windows và Android để dùng bản sửa kết nối.

## 1.1.0 · 28/12/2026

- Thêm **Liên tục** trên các mô hình hỗ trợ. Đọc mô hình và mức suy luận mặc định từ Codex trên PC.
- Chọn **Tiêu chuẩn**, **Fast** hoặc **Ultrafast** cạnh ô nhập tùy khả năng của từng mô hình. Ghi nhớ lựa chọn riêng cho máy và mô hình. Có thể dùng đồng thời Liên tục và Fast.
- Hiện hoạt động ngay trong luồng chat. Chạm để đọc lệnh, thư mục làm việc, trạng thái, thời gian, mã thoát và đầu ra được lưu. Sao chép riêng lệnh hoặc kết quả.
- Nhóm các hoạt động liên tiếp, hiển thị lỗi, giữ toàn bộ lệnh qua các trang lịch sử. Ứng dụng lấy đầu ra theo yêu cầu và làm mới chat trên PC khi có hoạt động mới.

## 1.0.0 · 28/12/2026

- Giao diện Windows và Android bằng tiếng Việt, có chế độ sáng và tối.
- Ghép thiết bị bằng đối chiếu mã, kết nối cáp USB hoặc mạng nội bộ, tự chuyển đường truyền và đo độ trễ.
- Chat toàn màn hình trên Android, thanh bên kéo từ mép trái, nhóm theo dự án Codex, chat ghim, gần đây, kho lưu trữ, tìm kiếm không dấu, cỡ chữ tùy chọn.
- Tạo, đọc, tiếp tục và tách nhánh hội thoại. Hỗ trợ gửi ảnh, đọc lại ảnh nội tuyến, soạn bằng giọng nói khi Android hỗ trợ, phản hồi trực tiếp, bổ sung và dừng lượt.
- Hạn mức 5 giờ, tuần, tốc độ tok/s và bảng tài khoản ẩn danh từ Cockpit.
- Truyền cửa sổ Codex thật, thu phóng, điều khiển, nhập văn bản, nhảy đến thanh bên và ô nhập. Chỉ truyền các vùng hình thay đổi.
- Xem và điều khiển Android qua scrcpy bằng USB hoặc ADB Wi-Fi. Chiếu H.264 trực tiếp qua phiên Umi Link, có quyền chạm từng phiên khi đã bật dịch vụ Trợ năng.
- Gói Windows x64 tự chứa .NET, APK Android ký riêng và kết quả kiểm thử kèm hướng dẫn.

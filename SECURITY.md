# Bảo mật Umi Link

**Nếu mất điện thoại**, vào **Thiết bị** trên PC và chọn **Hủy ghép** ở đúng điện thoại. Để dừng mọi truy cập ngay, dùng **Tạm dừng kết nối** hoặc **Cài đặt → Thoát ứng dụng**. Nút đóng cửa sổ có thể chỉ thu nhỏ xuống khay. Để ngắt riêng đường hầm, tắt **Internet** trong **Đường truyền**.

Việc công khai mã nguồn và gói cài không cấp quyền truy cập một PC. Mỗi máy tự tạo danh tính khi cài. Bản cài mới mặc định tắt Internet và quyền nguồn. Thiết bị đã được cho phép từ bản cũ cần kết nối nội bộ lại để đăng ký khóa Internet 1.4.

## Ghép lần đầu

- Mở cửa sổ ghép trên PC trong mạng tin cậy. Mã 6 số và QR chỉ giúp tìm điện thoại. Không dùng chúng làm mật khẩu. QR không có khóa riêng, chỉ chấp nhận đúng định dạng ghép, IPv4 nội bộ cùng mạng và thời hạn ngắn. Camera chỉ dùng sau khi bấm bật, không yêu cầu mic. Ảnh và khung hình được đọc trong ứng dụng.
- Đối chiếu mã kiểm tra trên hai màn hình. Hai máy tự tính mã từ chứng chỉ đã trao đổi. Không chấp nhận khi mã khác, khi thấy yêu cầu lạ hoặc khi không trực tiếp kiểm tra được cả hai bên. Mã hết hạn, từ chối hoặc ngắt phiên trước khi hoàn tất sẽ không cấp quyền cho thiết bị lạ.
- PC phải mở ghép và cả hai bên phải đồng ý. Không hỗ trợ ghép thiết bị mới qua đường hầm Internet. Tên máy và địa chỉ IP không phải danh tính được tin cậy.

## Khi bật Internet

1. **Mở đường truyền** — Umi Link trên Windows mở kết nối đi ra qua Cloudflare. Đầu nhận cục bộ chỉ lắng nghe trên loopback. Không chuyển tiếp cổng router, không công khai ADB, giao diện quản trị, Codex CLI hay thư mục dự án. [Địa chỉ nhanh](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/) có thể đổi khi mở lại và không có cam kết thời gian hoạt động. Với tên miền riêng, chủ máy tự quản lý kết nối Cloudflare. Tắt Umi Link sẽ đóng đầu nhận của ứng dụng.
2. **Xác thực** — Điện thoại kết nối qua WSS, sau đó thiết lập TLS 1.2 hoặc 1.3 với PC. Hai đầu kiểm tra chứng chỉ đã ghi nhớ. PC chỉ nhận thiết bị đang có quyền Internet và đã xác nhận lưu khóa qua USB hoặc LAN. Trước khi gửi dữ liệu ứng dụng, PC yêu cầu thêm bằng chứng HMAC-SHA-256 trên thử thách ngẫu nhiên riêng của phiên, gắn với cả hai danh tính. Khóa 256 bit riêng từng thiết bị, tách khỏi khóa tìm địa chỉ và khóa duyệt lệnh nguồn. Đây là lớp bảo vệ thiết bị, không thay thế việc bảo vệ điện thoại vật lý.
3. **Tìm địa chỉ** — Nếu bật tự tìm, địa chỉ cùng mốc thời gian được mã hóa bằng AES-256-GCM và gửi tới [ntfy.sh](https://docs.ntfy.sh/subscribe/api/) trên kênh ngẫu nhiên của từng máy. Bản tin hết hạn sau 6 giờ, kiểm tra đúng cặp máy và mốc phát hành. Không gửi hội thoại, thông báo Codex hay mã ghép tới dịch vụ này. Có thể tắt tự tìm hoặc dùng tên miền riêng. Cloudflare, dịch vụ tìm địa chỉ và nhà cung cấp mạng vẫn có thể quan sát thông tin kết nối như IP, thời gian, dung lượng hoặc tên miền.
4. **Thu hồi** — Tắt Internet dưới tên điện thoại sẽ ngắt phiên từ xa và xóa khóa truy cập cùng khóa tìm địa chỉ dành cho máy đó. Cấp lại cần kết nối nội bộ. Tắt công tắc Internet tổng thể dừng đường hầm nhưng vẫn giữ danh sách máy đã ghép. Hủy ghép thu hồi cả truy cập qua LAN và USB. Hủy tác vụ đang chạy riêng nếu cần.
5. **Nguồn PC** — Cấp riêng từng điện thoại. Chỉ đăng ký khóa ký qua kết nối nội bộ. Khi gửi lệnh, Android cần xác thực hệ thống và ký thử thách gắn với thiết bị và thao tác. Có thời gian đếm ngược để hủy. Thu hồi quyền, mất phiên trước hạn hoặc thoát ứng dụng làm mất hiệu lực lệnh đang chờ.

Lưu lượng qua mạng công cộng có thể bị gián đoạn hoặc làm chậm. Giới hạn số phiên bắt tay, thời gian chờ và kích thước gói trước xác thực chỉ giảm mức ảnh hưởng, không thể đảm bảo chống mọi hình thức từ chối dịch vụ. Nếu cần kiểm soát hạ tầng nghiêm ngặt hơn, giữ Internet tắt hoặc dùng kết nối riêng do bạn quản lý.

## Kiểm tra trạng thái máy

Bảng chọn máy chỉ kiểm tra các máy đã ghép. Gói quảng bá Wi-Fi là tín hiệu tìm đường. Để hiển thị trực tuyến, Android so chứng chỉ đã lưu và kiểm tra phản hồi trong kênh TLS. PC xác minh điện thoại còn được ghép. Trên Internet vẫn yêu cầu quyền thiết bị, khóa đã đăng ký tại chỗ và bằng chứng riêng của phiên. Yêu cầu trạng thái không mở ghép đôi, không thay phiên đang làm việc và không nhận nội dung Codex, quyền điều khiển, địa chỉ mới hay thông tin tài khoản.

Ứng dụng dừng kiểm tra các máy khác khi đóng bảng hoặc ẩn ứng dụng. Trên mạng tính phí, kiểm tra các đường Internet phụ cần xác nhận riêng từng lần. Phiên chính vẫn dùng lựa chọn kết nối của người dùng và tuân theo ngân sách.

## Dữ liệu và quyền

- **Ghim hội thoại** lưu cục bộ tối đa 100 mã chat trên mỗi PC, tách theo danh tính máy. Không lưu thêm tiêu đề, nội dung hoặc ảnh. Ghim không mở quyền đọc chat và không thay đổi tệp cấu hình Codex. Quên máy xóa danh sách ghim tương ứng.
- **Ngân sách Android** lưu kỳ, tổng dung lượng ước tính và mức giới hạn trong bộ nhớ riêng của ứng dụng. Không đọc lưu lượng của ứng dụng khác, danh tính SIM hay thông tin nhà mạng. Người dùng tự đặt mức. Kiểm soát này không bảo đảm trần cước do lưu lượng đang truyền và khác biệt cách tính. Quyền ảnh, video và Terminal vẫn độc lập.

- Danh tính Windows và cấu hình ghép được bảo vệ theo tài khoản bằng [Windows DPAPI](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata). Android lưu khóa danh tính bằng [Android Keystore](https://developer.android.com/privacy-and-security/keystore). Khóa xác thực Internet, khóa tìm và địa chỉ từ xa lưu trên điện thoại được mã hóa bằng khóa Keystore. Không chia sẻ thư mục cấu hình, bản sao lưu thiết bị, ảnh mã ghép hoặc địa chỉ đường hầm.
- Chỉ chia sẻ thư mục cần dùng. Kiểm tra riêng quyền sửa, đồng bộ thư viện Codex, câu hỏi Desktop và hạn mức Codex. Khi bật đồng bộ, thiết bị tin cậy có thể đọc hội thoại và nội dung lệnh trong phạm vi đã chia sẻ. Dữ liệu do bạn gửi cho Codex vẫn theo cấu hình nhà cung cấp trên PC. Chỉ phê duyệt câu hỏi và lệnh đã đọc.
- **Toàn quyền Codex** mặc định tắt trên mỗi điện thoại mới. Chỉ ứng dụng Windows được cấp hoặc thu hồi quyền. Khi bật, tin đi vào hàng đợi của cuộc trò chuyện Desktop được chia sẻ. Phiên Desktop quyết định quyền thực thi, có thể vượt phạm vi mà quyền thư mục của chế độ cơ bản cho phép. Nếu phiên đang có toàn quyền, người điều khiển điện thoại có thể yêu cầu sửa hoặc xóa tệp, chạy lệnh và truy cập mạng bằng quyền của PC. Ưu tiên khóa điện thoại và chỉ bật trên máy cá nhân. Umi Link không tự bấm chấp thuận hộ bạn cho các biểu mẫu mà Desktop yêu cầu.
- **Quản lý hội thoại** cần Toàn quyền Codex. PC đối chiếu mã dự án, mã chat, mốc sửa và trạng thái lưu trữ với dữ liệu Codex. Lệnh xóa phải có xác nhận đúng số chat. Đây là thao tác trên lịch sử gốc. Với lượt Desktop đang chạy, ứng dụng chỉ tìm thao tác chuyển hướng trong cửa sổ Codex đã nhận diện khi tên chat và tin chờ phù hợp. Nếu mất xác nhận, không tự gửi lại.
- **Chọn máy tính** không cấp quyền mới. Mỗi PC có ghim chứng chỉ và thông tin kết nối riêng. Khi chuyển máy, Android hủy phiên cũ, ngừng nhận tệp, bỏ yêu cầu xác thực lệnh nguồn và lệnh terminal cũ. Tên bạn đặt trên điện thoại chỉ dùng để hiển thị.
- **Terminal** mặc định tắt. Chỉ bật trên PC cho từng thiết bị đã ghép. Mỗi yêu cầu cần xác nhận cụ thể trên máy nhận, kể cả khi đã cấp Toàn quyền Codex. Khi bật cả Internet và Terminal, điện thoại được phép gửi yêu cầu qua phiên từ xa đã xác thực. Không có cổng shell riêng. Windows từ chối chạy nếu Umi Link đang ở quyền quản trị, dùng PowerShell không nạp hồ sơ. Android tách lệnh vào dịch vụ không xuất ra ngoài, chạy với UID cách ly. Tắt chiếu màn hình trước khi duyệt. Lệnh có thể thay đổi dữ liệu và tiết lộ bí mật qua kết quả. Bộ lọc chỉ che một số mẫu phổ biến. Không duyệt lệnh không hiểu rõ.
- **Ảnh và video** được đọc theo tham chiếu thuộc chat. App xác minh lại dự án, mục tin, loại và kích thước tệp. Không có thao tác lấy tệp tùy ý bằng đường dẫn do điện thoại cung cấp. Chặn tệp ngoài phạm vi, liên kết chuyển hướng và định dạng không hỗ trợ. Bản xem dùng tệp tạm riêng không còn tên trên hệ thống tệp Android, chỉ mở được trong trình xem đang hoạt động. Android đóng tài nguyên khi rời ứng dụng. Quyền tải mặc định tắt trên mạng di động, mạng tính phí, VPN và mạng chưa xác định. Một phần dữ liệu đang truyền có thể đã rời máy trước khi phát hiện thay đổi mạng.
- **Hạn mức** ưu tiên dữ liệu Cockpit cục bộ. Khi thiếu dữ liệu, chỉ lấy phần trăm và thời điểm đặt lại từ phản hồi hạn mức của Codex. Không chuyển tên tài khoản, số dư, thông tin gói, thông tin đăng nhập hay khóa cho điện thoại.
- **Đồng bộ nhanh** dùng đường truyền đã ghép. PC chỉ theo dõi tệp do Codex xác định trong thư mục phiên, không nhận đường dẫn từ điện thoại. Tín hiệu báo đổi chỉ chứa loại sự kiện và mã yêu cầu. Để lấy nội dung, điện thoại phải đọc lại qua bước kiểm tra quyền dự án. PC giữ tạm dấu kiểm tra của tối đa một trang cho mỗi thiết bị. Việc đổi quyền dự án, ngắt kết nối và hết hạn theo dõi sẽ loại bỏ trạng thái này.
- **Hẹn gửi** lưu trên PC bằng DPAPI theo tài khoản Windows. Máy chủ xác định thiết bị từ kết nối đã xác thực và kiểm tra lại quyền, thư mục, mã hội thoại cùng trạng thái lưu trữ trước khi chuyển. Điện thoại chỉ đọc và sửa lịch của mình. Ứng dụng Windows quản lý mọi lịch đã lưu. Lịch tạo qua Internet vẫn cần quyền Internet khi đến hạn, kể cả sau khi sửa từ PC. Tắt quyền Internet của một thiết bị sẽ xóa các lịch từ xa của thiết bị đó.
- Điện thoại mất kết nối không hủy lịch. Muốn ngừng gửi, hủy lịch trước hạn, tạm dừng kết nối trên PC, thu hồi Toàn quyền Codex hoặc hủy ghép. Thu hồi không rút được tin đã vào hàng đợi Codex và không dừng tác vụ đã chạy. Khi được Codex xác nhận, PC xóa lịch và ghi biên nhận trong cùng một lần lưu mã hóa. Biên nhận chỉ gồm mã yêu cầu, thiết bị tạo lịch, cờ Internet, kết quả và hai mốc thời gian. Không lưu lại văn bản, thư mục, tiêu đề hay mã hội thoại trong biên nhận. Giữ tối đa 24 biên nhận cho mỗi thiết bị, 128 trên PC, trong 7 ngày. Điện thoại chỉ nhớ mã xác nhận mới nhất đã hiển thị của từng PC. Tin chưa gửi đã quá hạn khi mở lại được đánh dấu lỡ hẹn. Lịch sử của Codex có chính sách lưu riêng.
- Trên Android, bật khóa màn hình và **Khóa Umi Link** nếu cần. Dịch vụ nền có dòng trạng thái im lặng. Thông báo câu hỏi không ghi nội dung câu hỏi. Chế độ chat không cần root, gỡ lỗi USB hay Trợ năng. Chia sẻ màn hình qua Umi Link yêu cầu [xác nhận từng phiên](https://developer.android.com/media/grow/media-projection). ADB và scrcpy có quyền riêng, phải thu hồi ủy quyền gỡ lỗi riêng trong Android nếu không dùng nữa.
- Điện thoại đã root, phần mềm độc hại chạy cùng tài khoản Windows hoặc người đang có quyền điều khiển một thiết bị mở khóa có thể vượt ngoài phạm vi bảo vệ của ứng dụng. Trên máy root, thao tác kiểm tra là tùy chọn chỉ đọc tại điện thoại. Không có giao thức cho PC chạy lệnh root của Android.

## Cập nhật

Chỉ lấy gói cài từ [GitHub Releases của Umi Link](https://github.com/TDUmii/UmiLink/releases). Bản Windows chưa có chữ ký nhà phát hành Authenticode. Việc tải lần đầu vẫn cần kiểm tra đúng kho và nguồn đáng tin cậy. Bảng SHA-256 không thay thế xác minh chữ ký.

| Dấu vân tay công khai | SHA-256 |
| --- | --- |
| Khóa xác minh bản cập nhật, định dạng SPKI DER | `5f61166050d66318ca5c60e6124dff92e28227face3cba4f9a26d577981c3845` |
| Chứng chỉ ký APK chính thức | `baa3e4b042cf300e4b30353c72d04a26427dac0d4eb9d7db2f8b069e4d37ea08` |

Ứng dụng ghim khóa xác minh và kiểm tra chữ ký ECDSA P-256/SHA-256 của `UmiLink.update.json`. Dữ liệu được ký chứa phiên bản, kích thước và SHA-256 của bộ cài Windows, ZIP cập nhật và APK. Địa chỉ tải bị giới hạn ở GitHub và máy chủ tài sản GitHub qua HTTPS. Không thực thi lệnh do danh mục tải về cung cấp. Trình cập nhật trong app chỉ cài bản mới hơn. Bỏ qua một phiên bản không tắt kiểm tra cho những phiên bản sau.

Windows chỉ thay tệp thuộc gói, từ chối đường dẫn lạ và liên kết trong ZIP. Nếu gặp lỗi khi thay tệp, ứng dụng cố khôi phục các tệp cũ. Không tắt máy giữa lúc cài. Android kiểm tra tên gói, phiên bản, hàm băm và [chứng chỉ ký APK](https://developer.android.com/studio/publish/app-signing) trùng với bản đang chạy. Cài qua USB bằng PC yêu cầu APK đúng với mã băm nhúng trong gói Windows.

Bộ cài Windows đăng ký ứng dụng cho người dùng hiện tại. Chữ ký danh mục phát hành không phải chữ ký Authenticode của tệp EXE. Kiểm tra tệp từ kênh phát hành chính thức và mã SHA-256 trước khi chạy. Windows có thể hiển thị nhà phát hành chưa xác định.

Để xác minh ngoại tuyến, dùng mã nguồn của **đúng thẻ phát hành** đã kiểm tra khóa, đặt năm tệp tải về vào `dist/public` và chạy `./scripts/sign-update.ps1 -VerifyOnly` bằng PowerShell 7.2 trở lên. Thao tác này không cần khóa ký riêng. Mã băm công khai có thể so sánh thêm qua một kênh độc lập.

## Báo vấn đề

Dùng [báo cáo bảo mật riêng trên GitHub](https://github.com/TDUmii/UmiLink/security/advisories/new) cho vấn đề nhạy cảm. Nêu phiên bản, nền tảng và hành vi quan sát được. Không đăng khóa, ảnh màn hình thật, thông tin đăng nhập, nội dung Codex, địa chỉ đường hầm hoặc dữ liệu cá nhân lên issue công khai. Các bài kiểm thử trong dự án không phải chứng nhận kiểm định bảo mật độc lập.

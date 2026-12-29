# Thành phần sử dụng

Umi Link là công cụ độc lập, không đại diện cho OpenAI, Xiaomi, Google, Microsoft, Cockpit Tools hoặc Genymobile. Các tên dịch vụ thuộc bên sở hữu tương ứng.

## Thành phần trong gói

- Mã QR do [qrcode-generator](https://github.com/kazuhikoarase/qrcode-generator) tạo theo giấy phép MIT. Đọc ảnh và khung camera bằng [jsQR](https://github.com/cozmo/jsQR), giấy phép Apache-2.0. Các thành phần chạy cục bộ. Văn bản giấy phép nằm trong phần thông báo của ứng dụng.

- Android sử dụng [Java-WebSocket 1.6.1](https://github.com/TooTallNate/Java-WebSocket/tree/v1.6.1) và [SLF4J 2.0.17](https://www.slf4j.org/) gồm API và NOP, đều dùng giấy phép MIT. Xem [thông báo bản quyền](android/NOTICES.txt) hoặc mục giấy phép trong ứng dụng.

- Giao diện dùng React, Lucide, react-markdown, remark-gfm, Be Vietnam Pro và JetBrains Mono. Tên phiên bản và giấy phép của các gói được đóng trong giao diện nằm trong **Notices/interface.txt** của bản Windows và tài nguyên **notices.txt** của APK. Mở **Cài đặt → Umi Link** trên điện thoại để đọc.
- Ứng dụng Windows sử dụng .NET Desktop, Microsoft Edge WebView2 SDK, Microsoft.Data.Sqlite, SQLitePCLRaw và các thư viện hỗ trợ. Danh mục và giấy phép kèm theo ở **Notices/dependencies.txt**, **Notices/dotnet**, **Notices/WebView2** và **Notices/Apache-2.0.txt**. Các bản phát hành Windows không đóng gói trình duyệt Edge hoặc ứng dụng Codex.

## Bộ cài Windows

Bộ cài dùng [Inno Setup](https://jrsoftware.org/isinfo.php) của Jordan Russell và Martijn Laan. Xem [giấy phép](https://jrsoftware.org/ishelp/topic_license.htm). Trình biên dịch chỉ cần trên máy dựng gói.

## Tích hợp riêng

- Chế độ địa chỉ nhanh tải [cloudflared 2026.12.2 cho Windows x64](https://github.com/cloudflare/cloudflared/releases/tag/2026.12.2) từ GitHub của Cloudflare, xác minh SHA-256 và chỉ chạy theo phiên Umi Link. Tệp thực thi không nằm trong ZIP. Xem [giấy phép cloudflared](https://github.com/cloudflare/cloudflared/blob/master/LICENSE) và [giới hạn của Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/).
- Tùy chọn tự tìm địa chỉ sử dụng [API của ntfy.sh](https://docs.ntfy.sh/subscribe/api/). Máy chủ nhận bản tin địa chỉ đã mã hóa theo từng máy. Tính năng này không chuyển câu hỏi hay thông báo Codex sang ntfy.

- [Codex App Server](https://developers.openai.com/codex/app-server/) chạy qua stdio với Codex trên PC. [Cockpit Tools](https://github.com/jlcodes99/cockpit-tools) là nguồn hạn mức tùy chọn. Umi Link không phân phối hai ứng dụng này.
- [Android SDK Platform Tools](https://developer.android.com/tools/releases/platform-tools) được dùng nếu có sẵn hoặc tải theo yêu cầu từ Google. Xem [điều khoản Android SDK](https://developer.android.com/studio/terms).
- [scrcpy 5.2](https://github.com/Genymobile/scrcpy/releases/tag/v5.2) được tải theo yêu cầu từ dự án chính thức. Xem [giấy phép scrcpy](https://github.com/Genymobile/scrcpy/blob/v5.2/LICENSE). Gói tải ngoài được giữ riêng trong thư mục người dùng.
- [Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) phải có trên Windows. Android dùng WebView và hộp thoại chia sẻ màn hình của hệ điều hành.

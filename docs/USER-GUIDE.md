# WaveDock

WaveDock là app desktop cho Windows 10. Mở `dist/WaveDock-v8.exe` rồi bấm biểu tượng màn hình ở bên phải Dock để tạm ẩn thanh tác vụ trên màn hình chính. Explorer tiếp tục quản lý desktop và thư mục.

- Khi đã bật Dock, rời chuột khỏi thanh để tự ẩn. Đưa chuột sát mép dưới, ở vùng giữa màn hình, để gọi Dock lại. Menu chuột phải trên nền Dock có tùy chọn **Tự ẩn khi bật Dock**.
- Bấm **Ứng dụng** hoặc **Ctrl+Alt+Space** để tìm. Dùng ↑ ↓ chọn kết quả, Enter để mở và Esc để đóng.
- Dùng **Cửa sổ** để chuyển đến cửa sổ đang mở và **Công cụ** để mở các tiện ích Windows. Danh sách **Ứng dụng** lấy từ các lối tắt Start và app đã ghim.
- Chọn **Ghim vào Dock** trong bảng tìm kiếm hoặc **Chọn tệp…** để thêm tệp `.exe` hay `.lnk`. Bấm chuột phải vào biểu tượng để ghim, bỏ ghim hoặc mở cửa sổ mới.
- Bấm chuột phải vào biểu tượng ứng dụng đang chạy, chọn **Đóng cửa sổ**. Nếu có nhiều cửa sổ, chọn đúng cửa sổ muốn đóng. Ứng dụng có thể hỏi lưu trước khi đóng.
- Bấm biểu tượng để mở ứng dụng hoặc chuyển đến cửa sổ đang chạy. Khi có nhiều cửa sổ, chọn cửa sổ trong danh sách.
- Bấm biểu tượng màn hình có mũi tên để hiện lại thanh tác vụ. Bấm chuột phải vào nền dock và chọn **Thoát WaveDock** để đóng app.
- Nếu app chính bị dừng hoặc ngừng phản hồi, tiến trình theo dõi sẽ cố hiện lại thanh tác vụ. Nếu cả hai tiến trình bị tắt cùng lúc và thanh tác vụ vẫn ẩn, mở Task Manager bằng Ctrl+Shift+Esc, chọn Windows Explorer rồi chọn Restart.

App lưu danh sách ghim riêng trong `%LOCALAPPDATA%/WaveDock/pins.txt` và mặc định chỉ chạy khi bạn mở. Chế độ Dock áp dụng cho màn hình chính. Bản hiện tại dùng chấm màu để đánh dấu ứng dụng đang mở.

## Điều khiển hệ thống

Khi bật chế độ Dock, cụm điều khiển xuất hiện ở góc trên phải.

- **Wi-Fi** và **BT** mở Cài đặt Windows cho mạng không dây và thiết bị Bluetooth.
- **Âm** mở bộ trộn âm lượng Windows. Nút phần trăm mở cài đặt pin trên máy có pin.
- **Gõ** mở bộ chọn bàn phím Windows. Bấm **Khay** để mở menu UniKey hoặc icon của ứng dụng chạy nền từ khay Windows.
- **Đồng hồ** mở Action Center trên Windows 10 để xem thông báo. Rê chuột lên đồng hồ để xem ngày.
- **Khay** hiện thanh tác vụ gốc trong 30 giây. Bấm lại để đóng sớm. Bạn có thể ẩn cả cụm điều khiển từ menu chuột phải trên Dock.

## Tự bật khi đăng nhập

Bấm chuột phải vào nền Dock, bật **Khởi động cùng Windows**, sau đó bật **Tự bật Dock khi đăng nhập**. Nếu chỉ bật mục đầu tiên, WaveDock sẽ mở và thanh tác vụ Windows vẫn hiện. Nếu bật cả hai, WaveDock sẽ đợi thanh tác vụ xuất hiện rồi mới chuyển sang chế độ Dock. Sau 25 giây chờ, app bỏ qua lần tự bật đó.

Nút **Về Windows** cũng tắt tính năng tự bật Dock cho lần đăng nhập sau. Muốn WaveDock ngừng tự mở, tắt thêm **Khởi động cùng Windows**. Khi đổi vị trí tệp chạy, mở WaveDock tại vị trí mới rồi bật lại mục này để cập nhật lối tắt.

Chạy `Build.cmd` để biên dịch lại bằng trình biên dịch .NET Framework có sẵn trên Windows.

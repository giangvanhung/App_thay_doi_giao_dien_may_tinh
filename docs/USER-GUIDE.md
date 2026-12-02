# WaveDock

WaveDock là app desktop cho Windows 10. Mở `WaveDock.exe` rồi chọn **Bật Dock** để tạm ẩn thanh tác vụ trên màn hình chính. Explorer tiếp tục quản lý desktop và thư mục.

- Bấm **+** để ghim tệp ứng dụng `.exe`. Bấm chuột phải vào biểu tượng để ghim, bỏ ghim hoặc mở cửa sổ mới.
- Bấm biểu tượng để mở ứng dụng hoặc chuyển đến cửa sổ đang chạy. Khi có nhiều cửa sổ, chọn cửa sổ trong danh sách.
- Bấm **Về Windows** để hiện lại thanh tác vụ. Bấm chuột phải vào nền dock và chọn **Thoát WaveDock** để đóng app.
- Nếu app chính bị dừng hoặc ngừng phản hồi, tiến trình theo dõi sẽ cố hiện lại thanh tác vụ. Nếu cả hai tiến trình bị tắt cùng lúc và thanh tác vụ vẫn ẩn, mở Task Manager bằng Ctrl+Shift+Esc, chọn Windows Explorer rồi chọn Restart.

App lưu danh sách ghim riêng trong `%LOCALAPPDATA%/WaveDock/pins.txt` và mặc định chỉ chạy khi bạn mở. Chế độ Dock áp dụng cho màn hình chính. Bản hiện tại dùng viền màu để đánh dấu ứng dụng đang mở.

Chạy `Build.cmd` để biên dịch lại bằng trình biên dịch .NET Framework có sẵn trên Windows.

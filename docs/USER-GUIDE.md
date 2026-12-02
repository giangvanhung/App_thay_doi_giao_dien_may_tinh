# WaveDock

WaveDock là app desktop cho Windows 10. Mở `dist/WaveDock-v31.exe` rồi bấm biểu tượng màn hình ở bên phải Dock để tạm ẩn thanh tác vụ trên màn hình chính. Explorer tiếp tục quản lý desktop và thư mục.

- Khi đã bật Dock, rời chuột khỏi thanh để tự ẩn. Đưa chuột sát mép dưới, ở vùng giữa màn hình, để gọi Dock lại. Menu chuột phải trên nền Dock có tùy chọn **Ghim Dock luôn hiện**.
- Bấm **Ứng dụng** hoặc **Ctrl+Alt+Space** để tìm. Dùng ↑ ↓ chọn kết quả, Enter để mở và Esc để đóng.
- Dùng **Cửa sổ** để chuyển đến cửa sổ đang mở và **Công cụ** để mở các tiện ích Windows. Danh sách **Ứng dụng** lấy từ các lối tắt Start và app đã ghim.
- Chọn **Ghim vào Dock** trong bảng tìm kiếm hoặc **Chọn tệp…** để thêm tệp `.exe` hay `.lnk`. Bấm chuột phải vào biểu tượng để ghim, bỏ ghim hoặc mở cửa sổ mới.
- Bấm chuột phải vào biểu tượng ứng dụng đang chạy, chọn **Đóng cửa sổ**. Nếu có nhiều cửa sổ, chọn đúng cửa sổ muốn đóng. Ứng dụng có thể hỏi lưu trước khi đóng.
- Bấm biểu tượng để mở ứng dụng hoặc chuyển đến cửa sổ đang chạy. Bấm lại để chuyển lần lượt qua các cửa sổ của cùng ứng dụng. Bấm chuột phải để chọn theo tên.
- Bấm biểu tượng màn hình có mũi tên để hiện lại thanh tác vụ. Bấm chuột phải vào nền dock và chọn **Thoát WaveDock** để đóng app.
- Nếu app chính bị dừng hoặc ngừng phản hồi, tiến trình theo dõi sẽ cố hiện lại thanh tác vụ. Nếu cả hai tiến trình bị tắt cùng lúc và thanh tác vụ vẫn ẩn, mở Task Manager bằng Ctrl+Shift+Esc, chọn Windows Explorer rồi chọn Restart.

App lưu danh sách ghim riêng trong `%LOCALAPPDATA%/WaveDock/pins.txt` và mặc định chỉ chạy khi bạn mở. Chế độ Dock áp dụng cho màn hình chính. Vạch xanh đánh dấu ứng dụng đang dùng, vạch xanh xám ngắn đánh dấu ứng dụng đang mở ở nền. Ứng dụng đã ghim chưa mở không có dấu.

## Điều khiển hệ thống

Khi bật chế độ Dock, cụm điều khiển xuất hiện ngay trên Dock và tự ẩn cùng Dock.

- **Wi-Fi** và **BT** mở Cài đặt Windows cho mạng không dây và thiết bị Bluetooth.
- **Âm** mở bộ trộn âm lượng Windows. Nút phần trăm mở cài đặt pin trên máy có pin.
- **Biểu tượng bàn phím** mở menu cài đặt bàn phím và lối vào UniKey qua khay Windows. Nhấn **Esc** hoặc bấm ra ngoài để đóng menu. Dùng **Win+Space** để chuyển bộ gõ Windows trực tiếp.
- **Đồng hồ** mở Action Center trên Windows 10 để xem thông báo. Rê chuột lên đồng hồ để xem ngày.
- **Biểu tượng mũi tên lên** hiện thanh tác vụ gốc trong 30 giây và chuyển tiêu điểm tới vùng icon nhỏ. Dock vẫn hiện phía trên thanh tác vụ. Bạn có thể ẩn cả cụm điều khiển từ menu chuột phải trên Dock.

## Tự bật khi đăng nhập

Bấm chuột phải vào nền Dock, bật **Khởi động cùng Windows**, sau đó bật **Tự bật Dock khi đăng nhập**. Nếu chỉ bật mục đầu tiên, WaveDock sẽ mở và thanh tác vụ Windows vẫn hiện. Nếu bật cả hai, WaveDock sẽ đợi thanh tác vụ xuất hiện rồi mới chuyển sang chế độ Dock. Sau 25 giây chờ, app bỏ qua lần tự bật đó.

Nút **Về Windows** cũng tắt tính năng tự bật Dock cho lần đăng nhập sau. Muốn WaveDock ngừng tự mở, tắt thêm **Khởi động cùng Windows**. Khi đổi vị trí tệp chạy, mở WaveDock tại vị trí mới rồi bật lại mục này để cập nhật lối tắt.

Chạy `Build.cmd` để biên dịch lại bằng trình biên dịch .NET Framework có sẵn trên Windows.

Biểu tượng **File Explorer** luôn có trên Dock. Bảng tìm ứng dụng tự ẩn khi chuột đã đi vào rồi rời vùng bảng và Dock. Khi mở bảng bằng phím tắt, bạn có thể tìm bằng bàn phím ngay.

Bấm chuột phải trên Dock và chọn **Ghim Dock luôn hiện** để khóa Dock trên màn hình. Bỏ chọn để Dock tự ẩn khi rời chuột trong chế độ thay thanh tác vụ Windows. Khi Windows báo một cửa sổ cần chú ý, biểu tượng chuyển cam và Dock giữ mở đến khi cửa sổ được xem hoặc đóng.

Bấm **biểu tượng bánh răng** trên Dock để mở các nút điều khiển hệ thống. Bấm lại để thu gọn.

Trong menu chuột phải của Dock, chọn **Giao diện → Theo Windows / Sáng / Tối**. WaveDock lưu lựa chọn cho lần mở sau.

Bấm chuột phải vào **bánh răng** hoặc bấm **mũi tên lên** trong cụm điều khiển để mở menu ứng dụng chạy nền. Chọn **Mở bảng điều khiển UniKey** khi UniKey đang chạy, hoặc **Mở khay icon của Windows…** để xem toàn bộ icon hệ thống.

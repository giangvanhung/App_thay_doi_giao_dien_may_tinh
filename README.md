# WaveDock

Dock desktop cho Windows 10. Mở `dist/WaveDock-v40.exe` để tự đóng phiên bản WaveDock cũ đang chạy.

| Đường dẫn | Nội dung |
| --- | --- |
| `dist/WaveDock-v40.exe` | Bản chạy 32-bit dùng hằng ngày |
| `src/WaveDock.cs` | Thanh Dock, chuyển cửa sổ và tiến trình theo dõi thanh tác vụ |
| `src/Launcher.cs` | Tìm ứng dụng, cửa sổ và công cụ Windows |
| `src/SystemBar.cs` | Cụm điều khiển Windows ngay trên Dock |
| `src/StartupSettings.cs` | Tùy chọn đăng nhập và lối tắt Startup |
| `docs/USER-GUIDE.md` | Cách dùng và khôi phục thanh tác vụ |
| `Build.cmd` | Biên dịch bản chạy bằng .NET Framework trên Windows |

Các bản build mới trong `dist/` được bỏ qua khi thêm tệp vào Git. Chạy `Build.cmd` để tạo bản chạy sau khi clone.

Bản cũ nằm trong `dist/legacy/WaveDock.exe`.

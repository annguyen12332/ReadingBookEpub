# readingBook

Ứng dụng WPF (.NET 8) giúp đọc và quản lý sách điện tử (EPUB). Ứng dụng sử dụng WebView2 để hiển thị nội dung và thư viện VersOne.Epub để xử lý tệp EPUB.

## Mục lục
- **Giới thiệu**: tổng quan ứng dụng
- **Tính năng chính**: điểm nổi bật
- **Yêu cầu hệ thống**: môi trường cần thiết
- **Cài đặt & chạy**: chạy bằng Visual Studio hoặc .NET CLI
- **Cấu trúc dự án**: các tệp chính
- **Hướng dẫn sử dụng nhanh**: mở và đọc EPUB

## Giới thiệu
`readingBook` cho phép mở tệp EPUB, duyệt mục lục và đọc nội dung ngay trên Windows với giao diện WPF thân thiện.

## Tính năng chính
- Mở và hiển thị tệp EPUB.
- Duyệt mục lục (TOC), chuyển chương nhanh.
- Hiển thị bằng WebView2, hiệu năng tốt.

## Yêu cầu hệ thống
- Windows 10/11.
- .NET SDK 8.0+ hoặc Visual Studio 2022 (17.8+) để phát triển/chạy.
- Microsoft Edge WebView2 Runtime (đa số máy Windows đã có sẵn).

## Cài đặt & chạy
Thư mục dự án: `C:\Users\PC\source\repos\readingBook\readingBook`

### Chạy bằng Visual Studio
1. Mở Visual Studio 2022.
2. Vào `File` → `Open` → `Project/Solution...` và chọn `readingBook.csproj` (hoặc file `.sln` nếu có).
3. Chọn cấu hình `Debug` hoặc `Release`.
4. Nhấn `Start` (F5) để chạy.

### Chạy bằng .NET CLI
```powershell
cd "C:\Users\PC\source\repos\readingBook\readingBook"

dotnet restore

dotnet build -c Debug

dotnet run -c Debug
```
Khi build `Release`, file thực thi nằm tại `bin/Release/net8.0-windows/`.

## Cấu trúc dự án
- `App.xaml`, `App.xaml.cs`: Khởi tạo ứng dụng WPF.
- `MainWindow.xaml`, `MainWindow.xaml.cs`: Giao diện & logic chính.
- `SettingsWindow.xaml`, `SettingsWindow.xaml.cs`: Cửa sổ thiết lập.
- `readingBook.csproj`: Thiết lập dự án (.NET 8, WPF, WebView2, VersOne.Epub...).

## Hướng dẫn sử dụng nhanh
- Mở ứng dụng, chọn tệp EPUB để đọc.
- Dùng mục lục để chuyển chương.
- Điều chỉnh kích thước cửa sổ/zoom nếu có hỗ trợ trong UI.

## Đóng góp
- Tạo nhánh từ `main`, commit nhỏ gọn, mô tả rõ ràng.
- Mở Pull Request kèm mô tả/ảnh minh họa nếu cần.

## Giấy phép
Mặc định bản quyền thuộc tác giả. Vui lòng liên hệ để biết điều khoản sử dụng.

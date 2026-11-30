# Quy ước commit và nhật ký thay đổi

Áp dụng cho toàn bộ repo. Mỗi commit là một dòng nhật ký kỹ thuật: ngắn, đúng phạm vi, đọc lại sau này vẫn hiểu.

## 1. Định dạng

### Tiêu đề

```
<type>(<scope>): <mô tả ngắn gọn>
```

- `type` thuộc một trong: `vfx`, `audio`, `gameplay`, `shader`, `ui`, `perf`, `test`, `docs`, `chore`.
- `scope` là thành phần bị tác động, ví dụ `yasuo`, `zed`, `server`, `smoke`, `git`.
- Mô tả viết ở thể mệnh lệnh, không dấu chấm cuối, tối đa khoảng 72 ký tự.

### Thân commit

Thân commit viết dạng gạch đầu dòng, gồm ba nhóm thông tin khi có:

- Hạng mục thay đổi: tệp hoặc cơ chế nào được thêm, sửa, xóa.
- Tác động kỹ thuật: hành vi hoặc số liệu thay đổi (thông số, ngưỡng, hiệu năng).
- Kết quả kiểm thử thực tế: lệnh đã chạy và kết quả đo được. Chỉ ghi điều đã chạy thật.

Ví dụ:

```
vfx(yasuo): tune Q1 katana sori curvature to 0.42/0.35

- Reduce blade sweep on X from 0.85 to 0.42 and tip rise on Y from 0.55 to 0.35.
- Silhouette stays closer to a katana profile on close-up captures.
- dotnet test: all passed; close-up captures show no blowout.
```

### Điều cấm trong thông điệp

- Không chèn trailer `Co-Authored-By`, `Signed-off-by` của bên thứ ba.
- Không ghi chú về công cụ sinh mã hay công cụ hỗ trợ.
- Tác giả và người commit là chủ repo.

## 2. Gom nhóm (Atomic Commit)

- Cấm `git add .` và `git add -A`. Chỉ `git add <tệp>` theo tên.
- Mỗi commit chỉ chứa một cụm chức năng:
  - VFX và shader tách riêng.
  - Audio tách riêng.
  - UI và HUD tách riêng.
  - Công cụ và kiểm thử tách riêng.
- Không gộp hạng mục không liên quan vào chung một commit.

## 3. Tệp không đưa vào lịch sử

- Tệp cấu hình công cụ cục bộ, tệp sinh tự động, bộ ảnh chụp kiểm thử, ảnh tham chiếu cục bộ.
- Tệp thiết lập Unity bị chỉnh tự động sau mỗi lượt build (`ProjectSettings.asset`) chỉ được commit khi thay đổi là chủ ý.
- Thư mục `artifacts/`, `bin/`, `obj/`, `TestResults/`, `.vs/`, `.idea/`, `.vscode/`.

Một hook cục bộ kiểm tra tự động hai điều trên (thông điệp và danh sách tệp staged) trước khi commit được ghi nhận.

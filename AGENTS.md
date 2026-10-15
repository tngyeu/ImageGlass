# Quy tắc phát triển bản ImageGlass tùy chỉnh

- Làm việc trên `custom` hoặc nhánh `feature/<ten-tinh-nang>` tạo từ `custom`. Nền ổn định là `upstream/prod`; giữ nguyên nhánh `develop` của fork.
- Chỉ đồng bộ upstream khi người dùng yêu cầu. Không tự tạo lịch cập nhật hoặc đưa thay đổi từ `upstream/develop` vào bản tùy chỉnh.
- Trước khi đổi nhánh, merge, commit hoặc push, kiểm tra nhánh hiện tại, remote, index và thay đổi local. Bảo toàn công việc có sẵn; chỉ stage các file thuộc nhiệm vụ. Không reset lịch sử, `git clean`, force push hoặc tự xóa stash.
- Ưu tiên điểm mở rộng, plugin, cấu hình và tài nguyên sẵn có. Đặt logic riêng trong file/class/module riêng khi phù hợp; chỉ sửa tối thiểu các điểm kết nối với mã upstream. Không dựng thêm framework tùy chỉnh khi chưa cần.
- Giữ phong cách và cấu trúc upstream; đọc `CONTRIBUTING.md` và hướng dẫn trong thư mục liên quan (ví dụ `source/CLAUDE.md`) trước khi sửa mã. Không format hàng loạt, đổi tên diện rộng, sửa mã sinh tự động hoặc nâng dependency ngoài phạm vi nhiệm vụ.
- Mỗi tính năng hoặc bản sửa lỗi có commit riêng, ví dụ `feat(custom): ...`, `fix(custom): ...`. Tách refactor, tài liệu và merge upstream khỏi commit tính năng; ghi rõ mục đích và cách kiểm tra.
- Dùng merge để cập nhật nhánh đã công bố; không rebase/amend lịch sử đã push. Xem lại cả kết quả conflict do `rerere` áp dụng trước khi stage.
- Với thay đổi mã hoặc cập nhật upstream: build đúng project/kiến trúc, chạy kiểm tra liên quan và thử lại các tùy chỉnh. Báo rõ bước chưa thực hiện được. Với thay đổi chỉ gồm tài liệu/cấu hình Git, kiểm tra diff và trạng thái Git là đủ.
- Push nhánh tùy chỉnh về `origin`, không push lên `upstream` hoặc `develop`. Xem quy trình trong [CUSTOMIZATION.md](CUSTOMIZATION.md).

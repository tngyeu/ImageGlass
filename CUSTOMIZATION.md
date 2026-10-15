# Phát triển và cập nhật bản tùy chỉnh

## Cấu hình

- `origin`: https://github.com/tngyeu/ImageGlass.git — lưu nhánh `custom` của bạn.
- `upstream`: https://github.com/d2phap/ImageGlass.git — chỉ fetch nhánh ổn định `prod`.
- `custom` theo dõi `origin/custom`; được tạo từ `upstream/prod` tại `a8754cbade55f803a536b7d335a68ad1161c203f` ngày 15/10/2026. Giữ nguyên `develop`.
- Chỉ đồng bộ khi được yêu cầu, không có lịch cập nhật tự động. Quy tắc phát triển nằm trong [AGENTS.md](AGENTS.md).

Các cấu hình dưới đây chỉ áp dụng cho repository local; khi clone sang máy khác, chạy lại:

```powershell
git config --local rerere.enabled true
git config --local rerere.autoupdate false
git config --local remote.pushDefault origin
git config --local push.default simple
```

Remote `upstream` cũng là cấu hình local: trên bản clone mới chưa có remote này, thêm bằng `git remote add -t prod upstream https://github.com/d2phap/ImageGlass.git` và làm việc trên `custom` theo dõi `origin/custom`.

[`rerere`](https://git-scm.com/docs/git-rerere) ghi nhớ cách giải quyết conflict trong `.git/rr-cache` của máy hiện tại. Kết quả tái sử dụng vẫn cần được xem lại và `git add` thủ công.

## Đồng bộ từ upstream

Chạy từ thư mục gốc repository. Kiểm tra `git status --short --branch` trước: nếu có công việc dở dang, lưu bằng commit riêng hoặc `git stash push -u` và ghi lại nhánh/stash tương ứng trước khi chuyển nhánh. Chỉ merge khi index và worktree sạch; file bị ignore cần được bảo toàn riêng nếu có.

```powershell
git switch custom
git fetch --no-tags origin
git merge --ff-only origin/custom
git fetch --no-tags upstream
git log --oneline custom..upstream/prod
git diff --stat custom...upstream/prod
```

Kiểm tra kết quả từng lệnh trước khi tiếp tục. Nếu `--ff-only` thất bại, xem lịch sử và xử lý phân kỳ bằng merge có xem xét; không reset hoặc force push. Nếu upstream không có commit mới cần đưa vào `custom`, không cần merge.

Sau khi xem các thay đổi upstream, bắt đầu merge và giữ lại bước kiểm tra trước khi commit:

```powershell
git merge --no-ff --no-commit upstream/prod
```

## Xử lý conflict

```powershell
git status
git diff --name-only --diff-filter=U
git diff
```

- Sửa từng file, giữ cả hành vi upstream cần thiết và tùy chỉnh của bạn; không chọn toàn bộ `ours`/`theirs` một cách máy móc. Kiểm tra cả file mà `rerere` đã tự áp dụng kết quả.
- Chạy `git add -- <duong-dan-file>` cho từng file đã giải quyết, rồi xem `git diff --cached` và `git diff --cached --check`. `git diff --name-only --diff-filter=U` phải không còn file nào.
- Nếu `rerere` áp dụng sai, dùng `git checkout --conflict=merge -- <duong-dan-file>` rồi `git rerere forget -- <duong-dan-file>` để giải quyết lại. Lệnh checkout này thay thế phần sửa chưa stage của file đó; lưu lại phần cần giữ trước.
- Muốn hủy lần merge đang diễn ra: `git merge --abort`. Nếu lỗi xảy ra sau khi đã commit/push, sửa bằng commit mới hoặc xem xét `git revert`; không reset lịch sử.

## Kiểm tra và hoàn tất

1. Xem `git diff --cached`, kiểm tra không còn conflict marker, thay đổi ngoài phạm vi hoặc file build được stage nhầm.
2. Đọc lại hướng dẫn build trong [CONTRIBUTING.md](CONTRIBUTING.md) nếu upstream thay đổi công cụ/dependency. Với ImageGlass 10 trên Windows x64, dùng .NET 10 SDK và lệnh sau từ thư mục gốc:

   ```powershell
   dotnet build .\source\ImageGlass.Win32\ImageGlass.Win32.csproj -c Debug -p:Platform=x64 -r win-x64
   ```

3. Khi chạy Debug, chép nội dung `source/__assets/__app/` cạnh executable theo hướng dẫn upstream. Thử khởi động, mở ảnh tĩnh/ảnh động, điều hướng, zoom và từng tính năng tùy chỉnh; chạy thêm kiểm tra liên quan nếu có. Nếu sửa bản v9, build và thử project trong `v9/` theo hướng dẫn tương ứng.
4. Khi kiểm tra đạt, hoàn tất merge và push:

   ```powershell
   git commit -m "merge: update custom from upstream/prod"
   git push origin custom
   git status --short --branch
   ```

Nếu đã stash, apply đúng stash trên nhánh ban đầu và kiểm tra lại; giữ stash đến khi xác nhận phục hồi đầy đủ. Không tự xóa stash. Ghi nhận commit upstream đã tích hợp, kết quả build/thử nghiệm và các bước còn thiếu.

## Yêu cầu Codex cho lần sau

> Hãy cập nhật nhánh custom của ImageGlass từ upstream/prod theo CUSTOMIZATION.md và AGENTS.md. Bảo toàn thay đổi local và các tùy chỉnh, giữ nguyên develop, xử lý conflict, kiểm tra build và các tính năng liên quan, rồi push custom lên origin. Không reset lịch sử hoặc force push.

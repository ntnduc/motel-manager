# LINQ trong .NET: kịch bản thuyết trình

Báo cáo giữa kỳ môn **Lập trình Windows**, 10 phút, 2 người trình bày.
File slide: `LINQ_Report.pptx` (13 slide). Mỗi slide có hiệu ứng chuyển trang, các phần tử tự hiện lần lượt nên không cần bấm thêm.

| Người | Slide | Thời lượng |
|---|---|---|
| **Thành viên 1** | 1 → 7 (mở đầu, khái niệm, cách hoạt động, toán tử) | ~5 phút |
| **Thành viên 2** | 8 → 13 (mẹo, ưu/nhược, đúng/sai, migration, demo, tổng kết) | ~5 phút |

> Trước khi trình bày: thay chữ "Thành viên 1 / Thành viên 2" ở slide 1 và 2 bằng tên thật.
> Nếu muốn sửa nội dung, chỉnh `build_deck.js` rồi build lại (xem cuối file).

---

## PHẦN 1: Thành viên 1

### Slide 1: Trang bìa (~20 giây)
> "Chào thầy cô và các bạn. Nhóm em xin trình bày đề tài **LINQ – Language Integrated Query trong .NET**. Nội dung gồm cách dùng, cách LINQ hoạt động bên trong, một số mẹo tối ưu và cách đưa migration vào quy trình phát triển."

### Slide 2: Lộ trình (~20 giây)
> "Bài gồm 2 phần. Em trình bày phần 1 về khái niệm và cách hoạt động. Bạn [Thành viên 2] trình bày phần 2 về mẹo thực tế, ưu nhược điểm, migration và demo."

### Slide 3: Vì sao dùng LINQ (~50 giây)
**Ý chính:** cùng một bài toán, code LINQ ngắn hơn và dễ đọc hơn.

> "Bài toán: lấy tên sinh viên có điểm từ 8 trở lên rồi sắp xếp A→Z.
> Bên trái là cách truyền thống: tạo list, vòng `foreach`, `if`, `Add`, cuối cùng `Sort`, tổng cộng 7 dòng.
> Bên phải là LINQ: một chuỗi `Where` → `Select` → `OrderBy` → `ToList`, đọc lên gần như câu tiếng Anh: *lọc điểm ≥ 8, lấy tên, sắp xếp, đưa về list*."

Ba lý do nên dùng (đọc theo 3 ô bên dưới):
1. **Ngắn gọn, dễ đọc**: code nói *muốn gì* thay vì *làm thế nào* (lập trình khai báo).
2. **Kiểm tra kiểu khi biên dịch**: gõ sai tên thuộc tính là lỗi ngay, có IntelliSense gợi ý. Viết SQL bằng chuỗi thì không được như vậy.
3. **Một cú pháp cho mọi nguồn**: List, mảng, XML, database (qua EF Core) đều viết giống nhau.

### Slide 4: Hai kiểu cú pháp (~40 giây)
> "LINQ có 2 cách viết. **Query syntax** giống SQL: `from … where … orderby … select`. **Method syntax** dùng phương thức mở rộng và lambda.
> Thực ra compiler sẽ **dịch query syntax sang method syntax**, nên hai cách cho kết quả hoàn toàn như nhau.
> Trong thực tế method syntax phổ biến hơn, vì các toán tử như `Count`, `Take`, `Distinct`, `Any` không có từ khóa trong query syntax."

*Kiến thức thêm:* query syntax tiện hơn khi có `join` nhiều bảng hoặc `let` (biến trung gian). Có thể trộn cả hai, ví dụ `(from s in students select s).Count()`.

### Slide 5: Cách hoạt động (~60 giây) ⭐ slide quan trọng
**Ý chính:** cùng một câu LINQ nhưng chạy theo 2 cách khác nhau tùy nguồn dữ liệu.

> "Nhánh trên là **IEnumerable<T>**, tức LINQ to Objects, dùng cho List và mảng trong bộ nhớ. Lambda `s => s.Score >= 8` được biên dịch thành một **delegate** `Func<T,bool>`, tức một hàm bình thường. LINQ duyệt từng phần tử trong RAM và gọi hàm đó.
> Nhánh dưới là **IQueryable<T>**, LINQ to Entities, dùng với EF Core. Lambda **không** được biên dịch thành hàm mà thành **Expression Tree**: một cấu trúc dữ liệu mô tả biểu thức. Provider của EF Core đọc cây này và **dịch thành câu SQL**, ví dụ `SELECT … WHERE Score >= 8`, rồi database thực thi.
> Nhờ vậy việc lọc diễn ra trên server và chỉ những dòng cần thiết được trả về."

*Nếu bị hỏi:* "Sao biết đang ở nhánh nào?" Xem kiểu biến: `DbSet<T>` / `IQueryable<T>` là nhánh SQL. Sau khi gọi `.ToList()` hoặc `.AsEnumerable()` thì mọi thứ phía sau chạy trong RAM.

### Slide 6: Deferred execution, thực thi trì hoãn (~50 giây)
> "Đây là đặc điểm hay gây bất ngờ nhất. Khi viết `var q = nums.Where(n => n > 1)` thì **chưa có gì chạy cả**, `q` chỉ là một *công thức*.
> Sau đó ta thêm số 4 vào list. Đến lúc `foreach` mới thực sự duyệt, nên kết quả là **2 3 4**: số 4 thêm sau vẫn xuất hiện."

- **Toán tử trì hoãn**: `Where, Select, OrderBy, GroupBy, Skip, Take…`, trả về query chứ chưa có dữ liệu.
- **Toán tử chạy ngay**: `ToList, ToArray, Count, First, Sum, Max…`, trả về giá trị cụ thể nên phải chạy.
- **Lợi ích**: có thể ghép nhiều điều kiện (ví dụ lọc theo form tìm kiếm) rồi mới chạy một lần, với EF Core là một câu SQL.
- **Bẫy**: duyệt query 2 lần thì nó chạy 2 lần (slide 10 sẽ nói kỹ).

### Slide 7: Toán tử thường dùng (~40 giây)
Đọc lướt theo nhóm, không cần đọc từng chữ:
> "LINQ có hơn 50 toán tử, nhưng hằng ngày chủ yếu dùng 8 nhóm này: **lọc** với `Where`, **chiếu** với `Select`, **sắp xếp** `OrderBy/ThenBy`, **nhóm** `GroupBy`, **kết hợp** `Join`, **kiểm tra** `Any/All`, **lấy phần tử** `First/Single`, và **tổng hợp** `Count/Sum/Max`."

*Kiến thức thêm:*
- `First` ném lỗi nếu rỗng, `FirstOrDefault` trả `null`/mặc định. `Single` ném lỗi nếu có **nhiều hơn 1** phần tử, dùng khi chắc chắn duy nhất (tìm theo khóa chính).
- `SelectMany` làm phẳng danh sách lồng, ví dụ lấy tất cả môn học của tất cả sinh viên.
- `ToLookup` giống `GroupBy` nhưng chạy ngay và tra cứu theo khóa được.

> Chuyển lời: "Phần tiếp theo về cách dùng LINQ hiệu quả trong thực tế, mời bạn [Thành viên 2]."

---

## PHẦN 2: Thành viên 2

### Slide 8: Mẹo tối ưu của developer (~60 giây)
1. **Chỉ lấy cột cần dùng**: `Select(x => new { x.Name })`. Khi đó EF Core sinh `SELECT Name` thay vì `SELECT *`, giảm dữ liệu truyền qua mạng.
2. **`Any()` thay `Count() > 0`**: `Any` dừng ngay khi thấy phần tử đầu tiên (SQL là `EXISTS`), còn `Count` phải đếm hết.
3. **`AsNoTracking()`**: khi chỉ đọc để hiển thị, tắt cơ chế theo dõi thay đổi của EF Core, nhanh hơn và tốn ít bộ nhớ hơn.
4. **Phân trang `Skip/Take`**: lưới chỉ hiện 20 dòng thì chỉ lấy 20 dòng. Công thức trang thứ `p` (bắt đầu từ 0): `Skip(p * size).Take(size)`.
5. **`ToDictionary`**: cần tra cứu nhiều lần theo Id thì chuyển sang Dictionary một lần (tra cứu O(1)), thay vì gọi `Where`/`First` lặp đi lặp lại (mỗi lần O(n)).
6. **Toán tử mới**: .NET 6 có `MaxBy`, `DistinctBy`, `Chunk` (chia lô). .NET 9 có `CountBy`, `Index`. Code ngắn hơn, không cần tự viết `GroupBy` vòng vo.

> "Ví dụ: muốn lấy sinh viên điểm cao nhất, trước phải `OrderByDescending(...).First()`, giờ chỉ cần `MaxBy(s => s.Score)`."

### Slide 9: Ưu và nhược điểm (~40 giây)
**Ưu điểm:** ngắn gọn, dễ bảo trì · type-safe và có IntelliSense · một cú pháp cho nhiều nguồn dữ liệu · dễ ghép và tái sử dụng query.

**Nhược điểm:**
- **Chậm hơn `for` ở vòng lặp nóng**: mỗi lambda là một lời gọi hàm, có thêm cấp phát iterator. Với ứng dụng thông thường thì không đáng kể, chỉ cần quan tâm ở code xử lý hàng triệu phần tử mỗi giây.
- **Khó debug chuỗi dài**: không đặt breakpoint giữa chuỗi được. Mẹo: tách ra biến trung gian, hoặc dùng LINQ debugging của Visual Studio.
- **SQL sinh ra có thể chưa tối ưu**: nên xem SQL bằng `query.ToQueryString()` hoặc bật logging của EF Core.
- **Bẫy deferred execution**: như đã nói ở slide 6.

### Slide 10: Dùng đúng và dùng sai (~60 giây) ⭐
Mỗi hàng đọc theo mẫu: *"Sai là…, đúng là…, vì…"*
1. **`ToList()` quá sớm**: `db.Orders.ToList().Where(...)` kéo **cả bảng** về RAM rồi mới lọc. Đặt `Where` trước `ToList` để việc lọc thành `WHERE` trong SQL.
2. **`Count() > 0`**: dùng `Any()`.
3. **Lỗi N+1**: duyệt danh sách đơn hàng rồi truy cập `o.Customer` sẽ sinh 1 query lấy đơn + N query lấy khách hàng. Dùng `Include` để lấy chung trong 1 câu SQL (hoặc `Select` ra đúng cột cần).
4. **Duyệt nhiều lần**: gọi `Count()` rồi `Sum()` trên cùng một query chưa materialize thì query chạy 2 lần (với DB là 2 lần truy vấn). Gọi `ToList()` một lần rồi dùng lại.

### Slide 11: Migration và pipeline (~60 giây)
**Liên hệ với LINQ:** LINQ to Entities sinh SQL dựa trên model C#. Nếu bảng thật trong DB khác model (thiếu cột chẳng hạn) thì query lỗi khi chạy. **EF Core Migration** giữ cho schema DB luôn khớp với model.

Quy trình 5 bước:
1. **Sửa model**, ví dụ thêm thuộc tính `Email` cho `Student`.
2. **Tạo migration**: `dotnet ef migrations add AddStudentEmail`. EF Core so sánh model với snapshot và sinh file C# mô tả thay đổi (`Up`/`Down`).
3. **Commit và mở Pull Request**: file migration được review như code bình thường.
4. **CI** (GitHub Actions / Azure DevOps): build, chạy test, rồi `dotnet ef migrations script --idempotent` để xuất file SQL làm artifact. *Idempotent* nghĩa là script tự kiểm tra migration nào đã chạy, nên chạy lại nhiều lần vẫn an toàn.
5. **CD**: áp dụng lên database bằng file SQL hoặc **migration bundle** (`efbundle`, một file chạy độc lập, không cần cài SDK trên server).

> "Lưu ý: không nên gọi `Database.Migrate()` lúc ứng dụng khởi động trên production. Nếu chạy nhiều instance, chúng có thể cùng lúc sửa DB. Ngoài ra ứng dụng cần quyền sửa schema, không an toàn."

### Slide 12: Demo WinForms (~40 giây)
> "Áp dụng vào môn học: form quản lý sinh viên có ô tìm kiếm và `DataGridView`. Mỗi lần gõ phím, sự kiện `TextChanged` chạy chuỗi LINQ: `Where` lọc theo tên chứa từ khóa, `OrderByDescending` xếp điểm giảm dần, `Select` chọn 3 cột cần hiển thị, `ToList` rồi gán vào `DataSource`. Lưới cập nhật ngay, không cần viết SQL hay vòng lặp."

*Ghi chú kỹ thuật:* phải `ToList()` vì `DataGridView.DataSource` cần một `IList`, không nhận `IEnumerable` đang trì hoãn. Nếu `_students` đến từ EF Core thì nên thêm `AsNoTracking()` và `Take(...)`.

### Slide 13: Tổng kết và hỏi đáp (~30 giây)
> "Tóm lại có 3 điều: **một**, LINQ giúp viết ít mà đọc dễ. **Hai**, cần hiểu nó chạy thế nào: IEnumerable hay IQueryable, và thực thi trì hoãn. **Ba**, dùng có kỷ luật: lọc trên DB, dùng `Any`, `AsNoTracking`, đưa migration vào CI/CD. Cảm ơn thầy cô và các bạn đã lắng nghe, nhóm em sẵn sàng nhận câu hỏi."

---

## Câu hỏi có thể gặp

| Câu hỏi | Gợi ý trả lời |
|---|---|
| LINQ có chậm không? | Với dữ liệu thông thường thì chênh lệch không đáng kể. Chỉ ở vòng lặp nóng (hàng triệu lần) mới nên dùng `for`. .NET 7+ đã tối ưu nhiều toán tử như `Sum`, `Min`, `Max` bằng SIMD. |
| `IEnumerable` khác `IQueryable` thế nào? | `IEnumerable`: chạy trong RAM bằng delegate. `IQueryable`: lambda thành Expression Tree và được dịch sang SQL, chạy trên DB. |
| `First` và `Single` khác nhau? | `First` lấy phần tử đầu tiên. `Single` đòi hỏi đúng 1 phần tử, có nhiều hơn thì ném lỗi. |
| Xem SQL do LINQ sinh ra thế nào? | `query.ToQueryString()` (EF Core 5+) hoặc bật `LogTo(Console.WriteLine)` trong `DbContext`. |
| Rollback migration được không? | `dotnet ef database update <TênMigrationTrước>`, hoặc xuất script từ migration A đến B. Mỗi migration có hàm `Down()` để đảo ngược. |
| PLINQ là gì? | `AsParallel()` cho phép chạy LINQ to Objects song song trên nhiều nhân CPU, hợp với tác vụ tính toán nặng. |

## Sửa và build lại slide
```bash
npm install pptxgenjs          # một lần, ở thư mục bất kỳ
NODE_PATH=<thư mục>/node_modules node build_deck.js
```
Nội dung từng slide nằm trong `build_deck.js`, mỗi slide là một khối `// ── n. ...`.

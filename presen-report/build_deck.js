/**
 * build_deck.js — Báo cáo giữa kỳ: LINQ trong .NET
 * Chạy:  NODE_PATH=<thư mục có node_modules pptxgenjs> node build_deck.js
 * Kết quả: LINQ_Report.pptx (có hiệu ứng chuyển slide + hiệu ứng xuất hiện)
 */
const path = require("path");
const fs = require("fs");
const pptxgen = require("pptxgenjs");
const JSZip = require("jszip");

// ── BRAND: Tech Green (technical) ─────────────────────────────────────────────
const C = {
  primary: "00897B", secondary: "00695C", accent: "FF6F00",
  ink: "1F2D2B", muted: "5F7471", bg: "F1F8F6", white: "FFFFFF",
  tint: "E0F2F1", line: "B2DFDB", code: "1E1E1E", darkBg: "0F2321",
  red: "D84315", redBg: "FBE9E7", green: "2E7D32", greenBg: "E8F5E9",
};
const FONT = "Calibri", MONO = "Consolas";
const TOTAL = 13;

const pres = new pptxgen();
pres.layout = "LAYOUT_16x9"; // 10 x 5.625 in
pres.title = "LINQ trong .NET";
pres.subject = "Báo cáo giữa kỳ - Lập trình Windows";

// ── Animation registry (post-processed into slide XML) ───────────────────────
const anims = {};
let slideNo = 0;
function newSlide(bg) {
  slideNo++;
  const s = pres.addSlide();
  s.background = { color: bg || C.bg };
  s._no = slideNo;
  anims[slideNo] = [];
  return s;
}
/** Register an entrance animation; returns objectName. opts.with = start with previous */
function A(s, effect = "fade", opts = {}) {
  const name = `anim_${s._no}_${anims[s._no].length}`;
  anims[s._no].push({ name, effect, with: !!opts.with });
  return name;
}

// ── Helpers ───────────────────────────────────────────────────────────────────
function header(s, kicker, title, who) {
  s.addText(kicker, { x: 0.5, y: 0.28, w: 7, h: 0.28, fontFace: FONT, fontSize: 11, bold: true, color: C.primary, charSpacing: 2, margin: 0 });
  s.addText(title, { x: 0.5, y: 0.55, w: 7.6, h: 0.6, fontFace: FONT, fontSize: 26, bold: true, color: C.ink, margin: 0, valign: "middle" });
  if (who) {
    const col = who === 1 ? C.primary : C.accent;
    s.addText(`Thành viên ${who}`, { x: 8.1, y: 0.32, w: 1.4, h: 0.3, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.15, fill: { color: col }, color: C.white, fontFace: FONT, fontSize: 10, bold: true, align: "center", valign: "middle", margin: 0 });
  }
  s.addText("LINQ trong .NET  ·  Lập trình Windows", { x: 0.5, y: 5.25, w: 5, h: 0.25, fontFace: FONT, fontSize: 9, color: C.muted, margin: 0 });
  s.addText(`${s._no} / ${TOTAL}`, { x: 8.5, y: 5.25, w: 1, h: 0.25, fontFace: FONT, fontSize: 9, color: C.muted, align: "right", margin: 0 });
}

const KW = new Set(["var", "new", "from", "in", "where", "select", "orderby", "if", "foreach", "private", "void", "object", "string", "int", "return", "true", "false", "null", "descending", "dotnet"]);
const TYPES = new Set(["List", "Console", "EventArgs", "IEnumerable", "IQueryable", "Func"]);
function highlight(lines) {
  const runs = [];
  lines.forEach((line, li) => {
    const toks = [];
    const re = /(\/\/.*$|#.*$)|("(?:[^"\\]|\\.)*")|(\b\d+(?:\.\d+)?\b)|([A-Za-z_]\w*)|(\s+)|(.)/g;
    let m;
    while ((m = re.exec(line))) {
      const t = m[0];
      let color = "D4D4D4";
      if (m[1]) color = "6A9955";
      else if (m[2]) color = "CE9178";
      else if (m[3]) color = "B5CEA8";
      else if (m[4]) {
        if (KW.has(t)) color = "569CD6";
        else if (TYPES.has(t)) color = "4EC9B0";
        else if (line[re.lastIndex] === "(") color = "DCDCAA";
        else color = "9CDCFE";
      }
      const last = toks[toks.length - 1];
      if (last && (last.color === color || /^\s+$/.test(t))) last.t += t;
      else toks.push({ t, color });
    }
    if (!toks.length) toks.push({ t: " ", color: "D4D4D4" });
    toks.forEach((k, i) => runs.push({ text: k.t, options: { color: k.color, breakLine: i === toks.length - 1 && li < lines.length - 1 } }));
  });
  return runs;
}
function code(s, lines, x, y, w, h, fs = 11, effect = "fade", aopts = {}) {
  s.addText(highlight(lines), {
    x, y, w, h, fontFace: MONO, fontSize: fs, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08,
    fill: { color: C.code }, valign: "top", margin: 10, paraSpaceAfter: 1, objectName: A(s, effect, aopts),
  });
}
function chip(s, text, x, y, w, h, fill, color = C.white, fs = 11, aopts = {}) {
  s.addText(text, { x, y, w, h, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.12, fill: { color: fill }, color, fontFace: FONT, fontSize: fs, bold: true, align: "center", valign: "middle", margin: 2, objectName: A(s, "fade", aopts) });
}
function arrow(s, x, y, w, color = C.primary, aopts = {}) {
  s.addShape(pres.shapes.LINE, { x, y, w, h: 0, line: { color, width: 2.25, endArrowType: "triangle" }, objectName: A(s, "wipe", aopts) });
}
function shadow() { return { type: "outer", color: "000000", opacity: 0.12, blur: 6, offset: 2, angle: 90 }; }

// ── 1. Title ─────────────────────────────────────────────────────────────────
{
  const s = newSlide(C.darkBg);
  s.addShape(pres.shapes.OVAL, { x: 6.2, y: -1.6, w: 5.5, h: 5.5, fill: { color: C.primary, transparency: 82 }, line: { color: C.primary, transparency: 100 } });
  s.addShape(pres.shapes.OVAL, { x: -1.2, y: 3.9, w: 3.2, h: 3.2, fill: { color: C.accent, transparency: 88 }, line: { color: C.accent, transparency: 100 } });
  s.addText("BÁO CÁO GIỮA KỲ  ·  LẬP TRÌNH WINDOWS", { x: 0.6, y: 1.05, w: 5, h: 0.3, fontFace: FONT, fontSize: 12, bold: true, color: C.accent, charSpacing: 2, margin: 0, objectName: A(s) });
  s.addText("LINQ", { x: 0.6, y: 1.4, w: 5, h: 1.2, fontFace: FONT, fontSize: 80, bold: true, color: C.white, margin: 0, objectName: A(s) });
  s.addText("Language Integrated Query trong .NET", { x: 0.6, y: 2.6, w: 5.2, h: 0.45, fontFace: FONT, fontSize: 22, color: "A7D8D2", margin: 0, objectName: A(s) });
  s.addText("Cách dùng  ·  Cách hoạt động  ·  Mẹo tối ưu  ·  Migration", { x: 0.6, y: 3.1, w: 5.2, h: 0.35, fontFace: FONT, fontSize: 13, color: "80CBC4", margin: 0, objectName: A(s, "fade", { with: true }) });
  chip(s, "Thành viên 1", 0.6, 4.05, 1.7, 0.42, C.primary, C.white, 12);
  chip(s, "Thành viên 2", 2.45, 4.05, 1.7, 0.42, C.accent, C.white, 12, { with: true });
  code(s, [
    "// Lấy tên SV giỏi, A → Z",
    "var gioi = from s in students",
    "           where s.Score >= 8",
    "           orderby s.Name",
    "           select s.Name;",
  ], 5.8, 1.6, 3.7, 1.45, 12);
}

// ── 2. Agenda ────────────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "NỘI DUNG", "Lộ trình 10 phút");
  const parts = [
    { x: 0.5, col: C.primary, head: "PHẦN 1  ·  Thành viên 1  ·  ~5 phút", items: [["01", "LINQ là gì & vì sao dùng"], ["02", "Hai kiểu cú pháp"], ["03", "LINQ hoạt động thế nào"], ["04", "Thực thi trì hoãn"], ["05", "Toán tử thường dùng"]] },
    { x: 5.1, col: C.accent, head: "PHẦN 2  ·  Thành viên 2  ·  ~5 phút", items: [["06", "Mẹo tối ưu của developer"], ["07", "Ưu & nhược điểm"], ["08", "Dùng đúng vs dùng sai"], ["09", "Migration trong pipeline"], ["10", "Demo WinForms & tổng kết"]] },
  ];
  parts.forEach((p, i) => {
    s.addText(p.head, { x: p.x, y: 1.45, w: 4.4, h: 0.5, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: p.col }, color: C.white, fontFace: FONT, fontSize: 13, bold: true, margin: 12, valign: "middle", objectName: A(s) });
    const runs = [];
    p.items.forEach(([n, t], k) => {
      runs.push({ text: n + "   ", options: { fontFace: MONO, bold: true, color: p.col, fontSize: 16 } });
      runs.push({ text: t, options: { color: C.ink, fontSize: 15, breakLine: k < p.items.length - 1 } });
    });
    s.addText(runs, { x: p.x, y: 2.05, w: 4.4, h: 2.95, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.white }, line: { color: C.line, width: 1 }, fontFace: FONT, margin: 14, valign: "middle", paraSpaceAfter: 9, shadow: shadow(), objectName: A(s) });
  });
}

// ── 3. Why LINQ ─────────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "01  ·  VÌ SAO DÙNG LINQ", "Cùng một bài toán, ít code hơn", 1);
  s.addText("Bài toán: lấy tên sinh viên có điểm ≥ 8, sắp xếp A → Z", { x: 0.5, y: 1.22, w: 9, h: 0.3, fontFace: FONT, fontSize: 13, italic: true, color: C.muted, margin: 0 });
  chip(s, "✗  Không dùng LINQ  ·  7 dòng", 0.5, 1.65, 2.6, 0.32, C.redBg, C.red, 11);
  code(s, [
    "var result = new List<string>();",
    "foreach (var s in students)",
    "{",
    "    if (s.Score >= 8)",
    "        result.Add(s.Name);",
    "}",
    "result.Sort();",
  ], 0.5, 2.05, 4.25, 2.05, 11.5);
  arrow(s, 4.82, 3.05, 0.38, C.accent);
  chip(s, "✓  Dùng LINQ  ·  1 biểu thức", 5.25, 1.65, 2.6, 0.32, C.greenBg, C.green, 11);
  code(s, [
    "var result = students",
    "    .Where(s => s.Score >= 8)",
    "    .Select(s => s.Name)",
    "    .OrderBy(n => n)",
    "    .ToList();",
  ], 5.25, 2.05, 4.25, 2.05, 11.5);
  ["Ngắn gọn, đọc như câu", "Kiểm tra kiểu khi biên dịch", "Một cú pháp cho mọi nguồn"].forEach((t, i) =>
    chip(s, t, 0.5 + i * 3.05, 4.35, 2.9, 0.55, C.tint, C.secondary, 13, { with: i > 0 }));
}

// ── 4. Syntax ───────────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "02  ·  CÚ PHÁP", "Query syntax và Method syntax", 1);
  chip(s, "Query syntax  ·  giống SQL", 0.5, 1.4, 2.6, 0.34, C.tint, C.secondary, 11);
  code(s, [
    "var q = from s in students",
    "        where s.Score >= 8",
    "        orderby s.Name",
    "        select s.Name;",
  ], 0.5, 1.82, 4.0, 1.7, 12.5);
  s.addText("compiler\nchuyển thành", { x: 4.55, y: 2.25, w: 0.9, h: 0.5, fontFace: FONT, fontSize: 9, color: C.muted, align: "center", margin: 0, objectName: A(s) });
  arrow(s, 4.6, 2.85, 0.8, C.accent, { with: true });
  chip(s, "Method syntax  ·  lambda", 5.5, 1.4, 2.6, 0.34, C.tint, C.secondary, 11);
  code(s, [
    "var q = students",
    "    .Where(s => s.Score >= 8)",
    "    .OrderBy(s => s.Name)",
    "    .Select(s => s.Name);",
  ], 5.5, 1.82, 4.0, 1.7, 12.5);
  s.addText([
    { text: "Kết quả như nhau.  ", options: { bold: true, color: C.ink } },
    { text: "Method syntax phổ biến hơn vì có đủ toán tử: Count, Take, Distinct, Any… không có từ khóa query.", options: { color: C.muted } },
  ], { x: 0.5, y: 3.85, w: 9.0, h: 0.85, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.white }, line: { color: C.line, width: 1 }, fontFace: FONT, fontSize: 14, margin: 14, valign: "middle", objectName: A(s) });
}

// ── 5. How it works ─────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "03  ·  CÁCH HOẠT ĐỘNG", "Một câu lệnh, hai con đường thực thi", 1);
  s.addText([
    { text: "Câu LINQ", options: { bold: true, fontSize: 14, color: C.white, fontFace: FONT, breakLine: true } },
    { text: " ", options: { fontSize: 6, breakLine: true } },
    { text: "x.Where(\n s => s.Score >= 8)", options: { fontFace: MONO, fontSize: 11, color: "B2DFDB" } },
  ], { x: 0.5, y: 1.45, w: 1.85, h: 3.25, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.1, fill: { color: C.secondary }, align: "center", valign: "middle", margin: 6, objectName: A(s) });
  const lanes = [
    { y: 1.45, col: C.primary, label: "IEnumerable<T>  ·  LINQ to Objects  (List, Array…)", steps: ["Lambda → delegate\nFunc<T, bool>", "Chạy vòng lặp\ntrong RAM", "Kết quả\nđối tượng C#"] },
    { y: 3.15, col: C.accent, label: "IQueryable<T>  ·  LINQ to Entities  (EF Core)", steps: ["Lambda →\nExpression Tree", "Provider dịch\nsang SQL", "Database\nthực thi"] },
  ];
  lanes.forEach((L, li) => {
    s.addShape(pres.shapes.ROUNDED_RECTANGLE, { x: 2.7, y: L.y, w: 6.8, h: 1.55, rectRadius: 0.08, fill: { color: C.white }, line: { color: L.col, width: 1.25 }, objectName: A(s) });
    arrow(s, 2.38, L.y + 0.95, 0.3, L.col, { with: true });
    s.addText(L.label, { x: 2.9, y: L.y + 0.1, w: 6.4, h: 0.3, fontFace: MONO, fontSize: 11, bold: true, color: L.col, margin: 0, objectName: A(s, "fade", { with: true }) });
    L.steps.forEach((t, i) => {
      const x = 2.9 + i * 2.2;
      s.addText(t, { x, y: L.y + 0.52, w: 1.85, h: 0.85, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: li === 0 ? C.tint : "FFF3E0" }, color: C.ink, fontFace: FONT, fontSize: 12, bold: i === 0, align: "center", valign: "middle", margin: 4, objectName: A(s) });
      if (i < 2) arrow(s, x + 1.88, L.y + 0.95, 0.3, L.col, { with: true });
    });
  });
  s.addText("SQL chạy trên server → chỉ dữ liệu cần thiết được trả về", { x: 2.7, y: 4.78, w: 6.8, h: 0.3, fontFace: FONT, fontSize: 11, italic: true, color: C.muted, margin: 0, align: "right", objectName: A(s) });
}

// ── 6. Deferred execution ───────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "04  ·  DEFERRED EXECUTION", "Query chỉ chạy khi bạn lấy dữ liệu", 1);
  code(s, [
    "var nums = new List<int> { 1, 2, 3 };",
    "var q = nums.Where(n => n > 1); // ① chưa chạy",
    "nums.Add(4);                     // ② đổi dữ liệu",
    "foreach (var n in q)             // ③ chạy tại đây",
    "    Console.Write(n);            // → 2 3 4",
  ], 0.5, 1.4, 5.4, 1.85, 11.5);
  const steps = [
    ["1", "Khai báo query", "mới chỉ là \"công thức\"", C.muted],
    ["2", "Dữ liệu thay đổi", "query chưa đọc gì cả", C.muted],
    ["3", "foreach / ToList()", "lúc này mới THỰC THI", C.accent],
  ];
  steps.forEach(([n, t, d, col], i) => {
    const y = 1.4 + i * 0.64;
    s.addText(n, { x: 6.2, y, w: 0.48, h: 0.48, shape: pres.shapes.OVAL, fill: { color: col }, color: C.white, fontFace: FONT, fontSize: 15, bold: true, align: "center", valign: "middle", margin: 0, objectName: A(s) });
    s.addText([{ text: t, options: { bold: true, color: C.ink, fontSize: 13, breakLine: true } }, { text: d, options: { color: col === C.accent ? C.accent : C.muted, fontSize: 11 } }],
      { x: 6.8, y: y - 0.04, w: 2.8, h: 0.56, fontFace: FONT, margin: 0, valign: "middle", objectName: A(s, "fade", { with: true }) });
  });
  const boxes = [
    { x: 0.5, col: C.primary, t: "TRÌ HOÃN  (deferred)", ops: "Where · Select · OrderBy · Take" },
    { x: 5.1, col: C.accent, t: "NGAY LẬP TỨC  (immediate)", ops: "ToList · Count · First · Sum" },
  ];
  boxes.forEach((b) => s.addText([
    { text: b.t, options: { bold: true, color: b.col, fontSize: 12, fontFace: FONT, breakLine: true } },
    { text: b.ops, options: { fontFace: MONO, color: C.ink, fontSize: 12 } },
  ], { x: b.x, y: 3.6, w: 4.4, h: 1.0, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.white }, line: { color: b.col, width: 1.25 }, margin: 12, valign: "middle", paraSpaceAfter: 4, objectName: A(s) }));
  s.addText("Lợi ích: ghép nhiều điều kiện trước khi chạy  ·  Bẫy: duyệt nhiều lần = chạy nhiều lần", { x: 0.5, y: 4.75, w: 9, h: 0.3, fontFace: FONT, fontSize: 11, italic: true, color: C.muted, margin: 0, objectName: A(s) });
}

// ── 7. Operators ────────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "05  ·  TOÁN TỬ", "Bộ toán tử dùng hằng ngày", 1);
  const cards = [
    ["Lọc", "Where\nOfType", "Giữ phần tử thỏa điều kiện"],
    ["Chiếu", "Select\nSelectMany", "Biến đổi / làm phẳng"],
    ["Sắp xếp", "OrderBy\nThenBy", "Sắp xếp nhiều cấp"],
    ["Nhóm", "GroupBy\nToLookup", "Gom theo khóa"],
    ["Kết hợp", "Join\nZip", "Ghép hai nguồn dữ liệu"],
    ["Kiểm tra", "Any · All\nContains", "Trả về true / false"],
    ["Phần tử", "First · Single\n…OrDefault", "Lấy đúng một phần tử"],
    ["Tổng hợp", "Count · Sum\nMax · Average", "Tính ra một giá trị"],
  ];
  cards.forEach(([cat, ops, d], i) => {
    const col = i % 4, row = Math.floor(i / 4);
    s.addText([
      { text: cat.toUpperCase(), options: { bold: true, color: row === 0 ? C.primary : C.accent, fontSize: 12, fontFace: FONT, charSpacing: 1, breakLine: true } },
      { text: ops, options: { fontFace: MONO, bold: true, color: C.ink, fontSize: 13, breakLine: true } },
      { text: d, options: { color: C.muted, fontSize: 11, fontFace: FONT } },
    ], { x: 0.5 + col * 2.3, y: 1.45 + row * 1.8, w: 2.1, h: 1.6, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.white }, line: { color: C.line, width: 1 }, margin: 10, valign: "top", paraSpaceAfter: 6, shadow: shadow(), objectName: A(s) });
  });
}

// ── 8. Pro tips ─────────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "06  ·  MẸO TỐI ƯU", "Thói quen hay của developer", 2);
  const tips = [
    ["Chỉ lấy cột cần dùng", "Giảm dữ liệu kéo từ DB", ".Select(x => new { x.Name })"],
    ["Any() thay Count() > 0", "Dừng ngay ở phần tử đầu tiên", "if (orders.Any(o => o.Paid))"],
    ["AsNoTracking khi chỉ đọc", "EF Core bỏ theo dõi thay đổi", "db.Students.AsNoTracking()"],
    ["Phân trang Skip / Take", "Không tải cả bảng lên lưới", ".Skip(p * size).Take(size)"],
    ["ToDictionary để tra cứu", "O(1) thay vì Where lặp lại", "list.ToDictionary(s => s.Id)"],
    ["Toán tử mới .NET 6 → 9", "Code còn ngắn hơn nữa", "MaxBy · DistinctBy\nChunk · CountBy"],
  ];
  const w = 2.866;
  tips.forEach(([t, d, c], i) => {
    const col = i % 3, row = Math.floor(i / 3);
    s.addText([
      { text: `0${i + 1}  `, options: { fontFace: MONO, bold: true, color: C.accent, fontSize: 14 } },
      { text: t, options: { bold: true, color: C.ink, fontSize: 14, breakLine: true } },
      { text: d, options: { color: C.muted, fontSize: 11, breakLine: true } },
      { text: c, options: { fontFace: MONO, color: C.secondary, fontSize: 10.5, bold: true } },
    ], { x: 0.5 + col * (w + 0.2), y: 1.4 + row * 1.8, w, h: 1.6, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.white }, line: { color: C.line, width: 1 }, fontFace: FONT, margin: 12, valign: "middle", paraSpaceAfter: 7, shadow: shadow(), objectName: A(s) });
  });
}

// ── 9. Pros & cons ──────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "07  ·  ĐÁNH GIÁ", "Ưu điểm và nhược điểm", 2);
  const cols = [
    { x: 0.5, head: "✓  ƯU ĐIỂM", col: C.green, bg: C.greenBg, items: ["Ngắn gọn, dễ đọc, dễ bảo trì", "Type-safe, có IntelliSense", "Một cú pháp cho List, XML, SQL", "Dễ ghép nối, tái sử dụng query"] },
    { x: 5.1, head: "✗  NHƯỢC ĐIỂM", col: C.red, bg: C.redBg, items: ["Chậm hơn for ở vòng lặp nóng", "Chuỗi dài khó debug từng bước", "SQL sinh ra có thể chưa tối ưu", "Dễ dính bẫy thực thi trì hoãn"] },
  ];
  cols.forEach((c) => {
    s.addText(c.head, { x: c.x, y: 1.4, w: 4.4, h: 0.5, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: c.col }, color: C.white, fontFace: FONT, fontSize: 15, bold: true, margin: 14, valign: "middle", objectName: A(s) });
    c.items.forEach((t, i) => s.addText(t, { x: c.x, y: 2.02 + i * 0.75, w: 4.4, h: 0.62, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: c.bg }, color: C.ink, fontFace: FONT, fontSize: 14, margin: 14, valign: "middle", objectName: A(s) }));
  });
}

// ── 10. Do vs Don't ─────────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "08  ·  DÙNG ĐÚNG – DÙNG SAI", "Những lỗi nên tránh", 2);
  chip(s, "✗  Nên tránh", 0.5, 1.35, 3.55, 0.38, C.red, C.white, 12);
  chip(s, "✓  Nên dùng", 4.2, 1.35, 3.55, 0.38, C.green, C.white, 12, { with: true });
  chip(s, "Vì sao", 7.9, 1.35, 1.6, 0.38, C.muted, C.white, 12, { with: true });
  const rows = [
    ["db.Orders.ToList()\n   .Where(o => o.Total > 100)", "db.Orders.Where(o => o.Total > 100)\n   .ToList()", "Lọc trên DB, không kéo cả bảng"],
    ["if (query.Count() > 0)", "if (query.Any())", "Không phải đếm hết"],
    ["foreach (var o in orders)\n   Show(o.Customer.Name); // N+1", "db.Orders\n   .Include(o => o.Customer)", "1 câu SQL thay vì N + 1"],
    ["var q = GetData().Where(f);\nq.Count(); q.Sum(...); // chạy 2 lần", "var list = GetData()\n   .Where(f).ToList();", "Chạy một lần, dùng nhiều lần"],
  ];
  rows.forEach(([bad, good, why], i) => {
    const y = 1.85 + i * 0.83;
    const box = (t, x, w, bg, col, first) => s.addText(t, { x, y, w, h: 0.7, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.06, fill: { color: bg }, line: { color: col, width: 1 }, fontFace: MONO, fontSize: 10.5, color: C.ink, margin: 8, valign: "middle", objectName: A(s, "fade", { with: !first }) });
    box(bad, 0.5, 3.55, C.redBg, "F4B4A5", true);
    box(good, 4.2, 3.55, C.greenBg, "A5D6A7", false);
    s.addText(why, { x: 7.9, y, w: 1.6, h: 0.7, fontFace: FONT, fontSize: 11, color: C.muted, valign: "middle", margin: 2, objectName: A(s, "fade", { with: true }) });
  });
}

// ── 11. Migration pipeline ──────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "09  ·  MIGRATION & PIPELINE", "Đưa EF Core Migration vào CI/CD", 2);
  s.addText("Query LINQ to Entities chỉ đúng khi schema DB khớp model C#  →  migration giữ hai bên đồng bộ", { x: 0.5, y: 1.18, w: 9, h: 0.3, fontFace: FONT, fontSize: 12, italic: true, color: C.muted, margin: 0 });
  const stages = [["DEV", 0.5, 5.3, C.primary], ["CI", 6.05, 1.6, C.secondary], ["CD", 7.9, 1.6, C.accent]];
  stages.forEach(([t, x, w, col], i) => chip(s, t, x, 1.6, w, 0.26, col, C.white, 10, { with: i > 0 }));
  const steps = [
    ["1", "Sửa Model", "Student.Email"],
    ["2", "Tạo migration", "migrations add"],
    ["3", "Commit + PR", "review file .cs"],
    ["4", "Build · Test", "script --idempotent"],
    ["5", "Deploy DB", "efbundle / .sql"],
  ];
  steps.forEach(([n, t, c], i) => {
    const x = 0.5 + i * 1.85;
    s.addText([
      { text: n, options: { fontSize: 20, bold: true, color: C.accent, breakLine: true } },
      { text: t, options: { fontSize: 13, bold: true, color: C.ink, breakLine: true } },
      { text: c, options: { fontSize: 9.5, fontFace: MONO, color: C.muted } },
    ], { x, y: 1.95, w: 1.6, h: 1.15, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.white }, line: { color: C.line, width: 1 }, fontFace: FONT, align: "center", valign: "middle", margin: 4, shadow: shadow(), objectName: A(s) });
    if (i < 4) arrow(s, x + 1.62, 2.52, 0.21, C.primary, { with: true });
  });
  code(s, [
    "# DEV: tạo migration từ thay đổi model",
    "dotnet ef migrations add AddStudentEmail",
    "# CI: xuất SQL an toàn để review / lưu artifact",
    "dotnet ef migrations script --idempotent -o migrate.sql",
    "# CD: đóng gói và áp dụng lên database",
    "dotnet ef migrations bundle -o efbundle",
    "./efbundle --connection \"$DB_CONN\"",
  ], 0.5, 3.35, 5.75, 1.72, 9.5);
  s.addText([{ text: "⚠  Tránh  ", options: { bold: true, color: C.red } }, { text: "Database.Migrate() khi app khởi động trên production", options: { color: C.ink } }],
    { x: 6.45, y: 3.35, w: 3.05, h: 0.8, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.redBg }, fontFace: FONT, fontSize: 11.5, margin: 10, valign: "middle", objectName: A(s) });
  s.addText([{ text: "✓  Nên  ", options: { bold: true, color: C.green } }, { text: "script idempotent: chạy lại nhiều lần vẫn an toàn", options: { color: C.ink } }],
    { x: 6.45, y: 4.27, w: 3.05, h: 0.8, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: C.greenBg }, fontFace: FONT, fontSize: 11.5, margin: 10, valign: "middle", objectName: A(s) });
}

// ── 12. WinForms demo ───────────────────────────────────────────────────────
{
  const s = newSlide();
  header(s, "10  ·  DEMO", "LINQ trong ứng dụng WinForms", 2);
  code(s, [
    "private void txtSearch_TextChanged(object sender, EventArgs e)",
    "{",
    "    string key = txtSearch.Text.Trim().ToLower();",
    "",
    "    dgvStudents.DataSource = _students",
    "        .Where(st => st.Name.ToLower().Contains(key))",
    "        .OrderByDescending(st => st.Score)",
    "        .Select(st => new { st.Id, st.Name, st.Score })",
    "        .ToList();",
    "}",
  ], 0.5, 1.4, 5.5, 2.45, 9.5);
  [["Where", "lọc"], ["OrderByDescending", "xếp"], ["Select", "chọn cột"]].forEach(([op, d], i) =>
    s.addText([{ text: op, options: { fontFace: MONO, bold: true, color: C.secondary } }, { text: "  " + d, options: { color: C.muted } }],
      { x: [0.5, 1.75, 4.05][i], y: 4.05, w: [1.15, 2.2, 1.95][i], h: 0.45, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.1, fill: { color: C.tint }, fontFace: FONT, fontSize: 11, align: "center", valign: "middle", margin: 2, objectName: A(s, "fade", { with: i > 0 }) }));
  // Mock window (static)
  const wx = 6.25, wy = 1.4, ww = 3.25;
  s.addShape(pres.shapes.RECTANGLE, { x: wx, y: wy, w: ww, h: 3.5, fill: { color: C.white }, line: { color: "90A4AE", width: 1 }, shadow: shadow() });
  s.addText("Quản lý sinh viên", { x: wx, y: wy, w: ww, h: 0.32, fill: { color: C.secondary }, color: C.white, fontFace: FONT, fontSize: 10, bold: true, margin: 8, valign: "middle" });
  s.addText("✕", { x: wx + ww - 0.35, y: wy, w: 0.3, h: 0.32, color: C.white, fontFace: FONT, fontSize: 10, align: "center", valign: "middle", margin: 0 });
  s.addText("Tìm:", { x: wx + 0.15, y: wy + 0.48, w: 0.45, h: 0.3, fontFace: FONT, fontSize: 10, color: C.ink, margin: 0, valign: "middle" });
  s.addText([{ text: "an", options: { color: C.ink } }, { text: "|", options: { color: C.accent, bold: true } }], { x: wx + 0.6, y: wy + 0.48, w: 2.5, h: 0.3, fill: { color: "FAFAFA" }, line: { color: C.primary, width: 1.25 }, fontFace: FONT, fontSize: 10, margin: 6, valign: "middle" });
  const hdr = { bold: true, color: C.white, fill: { color: C.primary } };
  const rows = [
    [{ text: "Id", options: hdr }, { text: "Name", options: hdr }, { text: "Score", options: hdr }],
    ["3", "Nguyễn Văn An", "9.2"], ["8", "Lê Hoàng Lan", "8.7"], ["5", "Phạm Thanh", "8.1"], ["11", "Đỗ Minh Quang", "7.5"],
  ].map((r, i) => i === 0 ? r : r.map((t) => ({ text: t, options: { fill: { color: i % 2 ? C.white : C.bg } } })));
  s.addTable(rows, { x: wx + 0.15, y: wy + 0.95, w: ww - 0.3, colW: [0.45, 1.8, 0.7], rowH: 0.34, fontFace: FONT, fontSize: 10, color: C.ink, border: { type: "solid", pt: 0.5, color: "CFD8DC" }, valign: "middle", margin: 3 });
  s.addText("Gõ từ khóa → lưới lọc ngay, không viết SQL", { x: wx + 0.15, y: wy + 2.85, w: ww - 0.3, h: 0.5, fontFace: FONT, fontSize: 10, italic: true, color: C.muted, align: "center", valign: "middle", margin: 0 });
}

// ── 13. Summary + Q&A ───────────────────────────────────────────────────────
{
  const s = newSlide(C.darkBg);
  s.addShape(pres.shapes.OVAL, { x: 7.0, y: 3.0, w: 4.5, h: 4.5, fill: { color: C.primary, transparency: 84 }, line: { color: C.primary, transparency: 100 } });
  s.addText("TỔNG KẾT", { x: 0.6, y: 0.45, w: 5, h: 0.3, fontFace: FONT, fontSize: 12, bold: true, color: C.accent, charSpacing: 2, margin: 0 });
  s.addText("3 điều cần nhớ", { x: 0.6, y: 0.75, w: 8, h: 0.6, fontFace: FONT, fontSize: 28, bold: true, color: C.white, margin: 0 });
  const take = [
    ["Viết ít, đọc dễ", "Biến vòng lặp thành câu truy vấn khai báo"],
    ["Hiểu cách nó chạy", "IEnumerable vs IQueryable, thực thi trì hoãn"],
    ["Dùng có kỷ luật", "Lọc trên DB, Any(), AsNoTracking, migration trong CI/CD"],
  ];
  take.forEach(([t, d], i) => s.addText([
    { text: `0${i + 1}`, options: { fontFace: MONO, fontSize: 22, bold: true, color: C.accent, breakLine: true } },
    { text: t, options: { fontSize: 16, bold: true, color: C.white, breakLine: true } },
    { text: d, options: { fontSize: 12, color: "A7D8D2" } },
  ], { x: 0.6 + i * 2.98, y: 1.6, w: 2.8, h: 1.75, shape: pres.shapes.ROUNDED_RECTANGLE, rectRadius: 0.08, fill: { color: "17403B" }, line: { color: C.primary, width: 1 }, fontFace: FONT, margin: 14, valign: "top", paraSpaceAfter: 5, objectName: A(s) }));
  s.addText("Cảm ơn thầy cô và các bạn đã lắng nghe!", { x: 0.6, y: 3.8, w: 8, h: 0.5, fontFace: FONT, fontSize: 20, color: C.white, margin: 0, objectName: A(s) });
  s.addText("Hỏi & Đáp", { x: 0.6, y: 4.3, w: 5, h: 0.7, fontFace: FONT, fontSize: 34, bold: true, color: C.accent, margin: 0, objectName: A(s) });
}

// ── Post-process: transitions + entrance animations ─────────────────────────
function timingXml(items) {
  let id = 4;
  const pars = items.map((it, i) => {
    const a = ++id, b = ++id, c = ++id;
    const wipe = it.effect === "wipe";
    const preset = wipe ? 'presetID="22" presetClass="entr" presetSubtype="8"' : 'presetID="10" presetClass="entr" presetSubtype="0"';
    return `<p:par><p:cTn id="${a}" ${preset} fill="hold" grpId="0" nodeType="${i === 0 ? "afterEffect" : "withEffect"}"><p:stCondLst><p:cond delay="${it.delay}"/></p:stCondLst><p:childTnLst>` +
      `<p:set><p:cBhvr><p:cTn id="${b}" dur="1" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst></p:cTn><p:tgtEl><p:spTgt spid="${it.id}"/></p:tgtEl><p:attrNameLst><p:attrName>style.visibility</p:attrName></p:attrNameLst></p:cBhvr><p:to><p:strVal val="visible"/></p:to></p:set>` +
      `<p:animEffect transition="in" filter="${wipe ? "wipe(left)" : "fade"}"><p:cBhvr><p:cTn id="${c}" dur="${wipe ? 400 : 500}"/><p:tgtEl><p:spTgt spid="${it.id}"/></p:tgtEl></p:cBhvr></p:animEffect>` +
      `</p:childTnLst></p:cTn></p:par>`;
  }).join("");
  const bld = items.map((it) => `<p:bldP spid="${it.id}" grpId="0" animBg="1"/>`).join("");
  return `<p:timing><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"><p:childTnLst><p:seq concurrent="1" nextAc="seek"><p:cTn id="2" dur="indefinite" nodeType="mainSeq"><p:childTnLst><p:par><p:cTn id="3" fill="hold"><p:stCondLst><p:cond delay="indefinite"/><p:cond evt="onBegin" delay="0"><p:tn val="2"/></p:cond></p:stCondLst><p:childTnLst><p:par><p:cTn id="4" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst>${pars}</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn><p:prevCondLst><p:cond evt="onPrev" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst><p:nextCondLst><p:cond evt="onNext" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst></p:seq></p:childTnLst></p:cTn></p:par></p:tnLst><p:bldLst>${bld}</p:bldLst></p:timing>`;
}

(async () => {
  const buf = await pres.write({ outputType: "nodebuffer" });
  const zip = await JSZip.loadAsync(buf);
  for (let n = 1; n <= slideNo; n++) {
    const p = `ppt/slides/slide${n}.xml`;
    let xml = await zip.file(p).async("string");
    let delay = 0, step = 280;
    const items = anims[n].map((a, i) => {
      const m = xml.match(new RegExp(`<p:cNvPr id="(\\d+)" name="${a.name}"`));
      if (!m) throw new Error(`Không tìm thấy ${a.name} trong slide ${n}`);
      if (i > 0 && !a.with) delay += step;
      return { id: m[1], effect: a.effect, delay: i === 0 ? 250 : delay + 250 };
    });
    const transition = (n === 1 || n === slideNo) ? '<p:transition spd="slow"><p:fade/></p:transition>' : '<p:transition spd="med"><p:push dir="u"/></p:transition>';
    xml = xml.replace("</p:clrMapOvr>", "</p:clrMapOvr>" + transition + (items.length ? timingXml(items) : ""));
    zip.file(p, xml);
  }
  const out = path.join(__dirname, "LINQ_Report.pptx");
  fs.writeFileSync(out, await zip.generateAsync({ type: "nodebuffer", compression: "DEFLATE" }));
  console.log("Đã tạo", out);
})();

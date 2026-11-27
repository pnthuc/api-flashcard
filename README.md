# Memora AI — Flashcard API & Modern Web App (v2)

Hệ thống học Flashcard thông minh kết hợp **ASP.NET Core 10 Minimal API**, thuật toán lặp lại ngắt quãng **FSRS-4.5 & SM-2**, tạo thẻ & giải thích chuyên sâu bằng **Google Gemini (`Google.GenAI` + Structured Outputs)**, cùng giao diện **React 19 + TypeScript + Vite**.

---

## ✨ Tính năng nổi bật (v2)

- **Clean Minimal API (.NET 10):**
  - Tách bạch rõ `Endpoints/`, `Services/`, `Dtos/`, `Validators/`, `Models/`, `Data/`.
  - Validation tự động qua `ValidationFilter<T>` chuẩn RFC 9457 `ProblemDetails`.
  - Xác thực **JWT Access Token (UTC)** kèm **Refresh Token Rotation** (băm SHA-256 trong DB) & Rate Limiting chống brute-force/spam AI.
  - Tài liệu API tương tác trực quan với **OpenAPI + Scalar UI** tại `/scalar/v1`.
- **AI thông minh với Gemini SDK chính thức (`Google.GenAI`):**
  - Sử dụng model thế hệ mới `gemini-4-hydrogen` cùng `ResponseJsonSchema` (**Structured Outputs**).
  - Sinh bộ thẻ theo **Chủ đề** hoặc trích xuất trực tiếp từ **Tài liệu / Ghi chú bài giảng dài** (tuỳ chọn số lượng 1–25 thẻ, độ khó `beginner | intermediate | advanced`, đa ngôn ngữ, gắn tag tự động).
  - Endpoint `/flashcards/{id}/explain` tạo giải thích bản chất, mẹo ghi nhớ (mnemonic) và ví dụ thực tế.
- **Thuật toán Ôn tập SRS kép & Phân tích tiến độ:**
  - Hỗ trợ song song **FSRS-4.5** (mặc định hiện đại) và **SM-2** cổ điển, kèm xem trước khoảng cách ôn tập (`10m`, `1d`, `3d`, `15d`...) trên từng nút đánh giá.
  - Lưu lịch sử `ReviewLogs`, tính **Current Streak / Longest Streak** và biểu đồ hoạt động 14 ngày.
  - Quản lý **Tags**, tìm kiếm toàn cục, lọc theo trạng thái (`new`, `learning`, `due`, `mastered`) và **Import / Export CSV & Anki TSV (`.txt`)**.
- **Giao diện Web hiện đại (`web/`):**
  - Thiết kế tối ưu cho bàn phím (`Space` lật thẻ, `1..4` chấm điểm, `H` mở gợi ý), chế độ Sáng/Tối tự động theo hệ thống (`light-dark()` + `<meta name="color-scheme">`), hộp thoại `<dialog>` chuẩn trợ năng.

---

## 🚀 Chạy nhanh trong 3 bước

### 1. Khởi động PostgreSQL bằng Docker Compose

```powershell
docker compose up -d
```

### 2. Cấu hình Gemini API Key & chạy Backend (.NET 10)

```powershell
# Đặt biến môi trường (hoặc dùng dotnet user-secrets set "Gemini:ApiKey" "YOUR_KEY")
$env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"

dotnet run --project AiFlashcard.Api.csproj
```

- API lắng nghe tại: `http://localhost:5296`
- Tài liệu **Scalar API UI**: `http://localhost:5296/scalar/v1`
- Healthcheck: `http://localhost:5296/health`
- Khi chạy ở môi trường `Development`, EF Core tự động chạy migration (`Database:AutoMigrate = true`).

### 3. Chạy Web Frontend (`web/`)

```powershell
cd web
npm.cmd install
npm.cmd run dev
```

Mở trình duyệt tại `http://localhost:5173` (Vite tự proxy `/api/*` sang `http://localhost:5296`).

---

## 🧪 Kiểm thử tự động (Unit & Integration Tests)

Bộ test trong `tests/AiFlashcard.Api.Tests` kiểm tra thuật toán FSRS-4.5, SM-2, tính chuỗi ngày học (streak), parser CSV/Anki và toàn bộ vòng đời HTTP API (Auth + Refresh Token + CRUD + AI + SRS):

```powershell
dotnet test AiFlashcard.Api.sln
```

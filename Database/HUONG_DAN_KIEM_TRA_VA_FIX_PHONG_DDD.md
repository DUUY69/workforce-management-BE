# 📋 Hướng Dẫn Kiểm Tra & Fix phong.ddd - Không Có Button Xác Nhận Lương

## ⚠️ QUY TRÌNH AN TOÀN

**LUÔN tuân theo thứ tự này:**
1. ✅ **KIỂM TRA** dữ liệu hiện tại (CHECK script)
2. 📊 **PHÂN TÍCH** kết quả kiểm tra
3. 🔧 **QUYẾT ĐỊNH** có cần fix hay không
4. ✏️ **THỰC HIỆN** fix (FIX script)
5. 🧪 **KIỂM CHỨNG** kết quả sau fix

---

## 🔍 BƯỚC 1: Kiểm Tra Hiện Tại

### Chạy Script Kiểm Tra
```
File: CHECK_PHONG_DDD_STATUS.sql
Địa điểm: BE/Database/
```

**Hướng dẫn chạy:**

#### 📌 Cách 1: SQL Server Management Studio (SSMS)
```
1. Mở SSMS
2. Connect tới database: WorkforceManagement
3. File → Open → CHECK_PHONG_DDD_STATUS.sql
4. Nhấn F5 (Execute)
5. Xem kết quả dưới tab "Messages" & "Results"
```

#### 📌 Cách 2: PowerShell (sqlcmd)
```powershell
$sqlServer = "YOUR_SERVER"
$database = "WorkforceManagement"
$scriptPath = "E:\AdminDasboard\workforce-management\BE\Database\CHECK_PHONG_DDD_STATUS.sql"

sqlcmd -S $sqlServer -d $database -i $scriptPath
```

#### 📌 Cách 3: Azure Data Studio
```
1. Mở Azure Data Studio
2. Connect → WorkforceManagement
3. File → Open → CHECK_PHONG_DDD_STATUS.sql
4. Ctrl+Shift+E (Execute)
```

---

## 📊 BƯỚC 2: Phân Tích Kết Quả

Script kiểm tra sẽ hiển thị:

### ✅ Trường Hợp 1: "CẦN CHẠY FIX"
```
🔴 CẦN CHẠY FIX: Có 2 phiếu lương có EmployeeConfirmStatus không hợp lệ
```

**Ý nghĩa:** Phong.ddd có phiếu lương với status không phải "Pending"/"None" → Button không hiển thị

**Cách fix:** → Đi tới **BƯỚC 3**

---

### ✅ Trường Hợp 2: "KHÔNG CẦN FIX"
```
🟢 KHÔNG CẦN FIX: phong.ddd đã có phiếu lương chờ xác nhận (status = Pending/None)
```

**Ý nghĩa:** Phong.ddd đã có status hợp lệ

**Cách fix:** 
- Nếu vẫn không thấy button → Kiểm tra:
  - ❌ phong.ddd có Role = "Employee" không?
  - ❌ phong.ddd có xác thực (login) thành công không?
  - ❌ Frontend có load đúng dữ liệu từ API không?
  - ❌ Browser cache cũ? → Clear cache & reload

---

### ✅ Trường Hợp 3: "CẦN KIỂM TRA"
```
🟡 CẦN KIỂM TRA: Tất cả phiếu đều đã xác nhận hoặc không có phiếu nào
```

**Ý nghĩa:** Hoặc phong.ddd chưa có phiếu lương nào, hoặc đã xác nhận hết

**Cách fix:**
- Nếu chưa có phiếu → Tạo phiếu lương trước
- Nếu đã xác nhận hết → Button không cần hiển thị (đúng)

---

## 🔧 BƯỚC 3: Thực Hiện Fix

### ⚠️ CHỈ CHẠY NẾU BƯỚC 2 CÓ KẾT LUẬN "CẦN CHẠY FIX"

```
File: FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql
Địa điểm: BE/Database/
```

**Script sẽ:**
- Tìm employee phong.ddd
- Reset `EmployeeConfirmStatus = "Pending"` cho phiếu lương cần fix
- Hiển thị dữ liệu trước/sau để kiểm chứng

**Hướng dẫn chạy:**

#### 📌 Cách 1: SSMS
```
1. Mở SSMS
2. File → Open → FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql
3. F5 (Execute)
4. Kiểm tra phần "SAU KHI FIX" để xác nhận
```

#### 📌 Cách 2: PowerShell
```powershell
sqlcmd -S YOUR_SERVER -d WorkforceManagement `
  -i "E:\AdminDasboard\workforce-management\BE\Database\FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql"
```

---

## 🧪 BƯỚC 4: Kiểm Chứng Kết Quả

Sau khi chạy FIX script:

### ✅ Kiểm Tra Database
Chạy CHECK script lần nữa để xác nhận:
```
CHECK_PHONG_DDD_STATUS.sql
↓
Kết quả phải là: "✓ Không tìm thấy phiếu lương nào có vấn đề"
```

### ✅ Kiểm Tra Frontend

**Phong.ddd kiểm tra:**
1. 🔴 Đóng hoàn toàn browser (không chỉ tab)
2. 🌐 Xoá cache:
   - Nhấn F12 (DevTools)
   - F5 (Refresh) → Right-click → Empty cache and hard refresh
   - Hoặc: Ctrl+Shift+Delete
3. 🔐 Đăng nhập lại vào hệ thống
4. 📊 Vào **Quản Lý Lương** (Dashboard)
5. 🔘 **Tìm phiếu lương chờ xác nhận**
6. ✅ **SẼ THẤY nút "Xác nhận phiếu lương đúng"**

### 📸 Dấu Hiệu Thành Công
- ✅ Nút xanh lá cây: "Xác nhận phiếu lương đúng" hiển thị
- ✅ Phong.ddd có thể bấm nút để xác nhận
- ✅ Sau xác nhận → Status thay đổi thành "Đã xác nhận"

---

## 📋 Bảng Quyết Định

| Kết Quả Check | Hành Động | Chạy Fix? |
|---|---|---|
| "CẦN FIX" + có phiếu lương | Chạy FIX script | ✅ CÓ |
| "KHÔNG CẦN FIX" + có Pending | Kiểm tra frontend/browser | ❌ KHÔNG |
| "CẦN KIỂM TRA" + chưa có phiếu | Tạo phiếu lương trước | ❌ KHÔNG |
| Không tìm thấy phong.ddd | Kiểm tra code/tên employee | ❌ KHÔNG |

---

## 🆘 Troubleshooting

### ❌ "Không tìm thấy phong.ddd"
**Giải pháp:**
```sql
-- Chạy query này để tìm employee phong:
SELECT Id, Code, FullName FROM Employees 
WHERE Code LIKE '%phong%' OR FullName LIKE '%phong%'
```

### ❌ "Script lỗi syntax"
**Giải pháp:**
- Đảm bảo SQL Server 2016+ trở lên
- Kiểm tra database `WorkforceManagement` tồn tại
- Kiểm tra quyền admin/sa trên database

### ❌ "Fix chạy xong vẫn không thấy button"
**Kiểm tra:**
1. Chạy CHECK script lần nữa → xem status sau fix
2. Xoá cache browser hoàn toàn
3. Kiểm tra Role của phong.ddd = "Employee" ?
4. Xem BE logs: `be-dev.log`

### ❌ "Sợ sửa nhầm dữ liệu"
**An toàn:**
- CHECK script chỉ SELECT, không thay đổi gì
- FIX script có TRANSACTION → có thể ROLLBACK
- Trước chạy FIX, kiểm tra kỹ output của CHECK

---

## 📞 Liên Hệ / Hỗ Trợ

Nếu gặp lỗi:
1. 📸 Chụp hình kết quả CHECK script
2. 📄 Lưu lại messages từ FIX script
3. 📋 Kiểm tra `be-dev.log` trong thư mục BE
4. 💬 Liên hệ admin/developer với thông tin trên

---

## ✅ Checklist Trước/Sau Fix

### Trước Fix
- [ ] Chạy CHECK_PHONG_DDD_STATUS.sql
- [ ] Xem kết quả kết luận rõ ràng
- [ ] In/chụp lại kết quả cho tài liệu

### Chạy Fix
- [ ] Backup database (tuỳ chọn nhưng nên làm)
- [ ] Chạy FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql
- [ ] Xem phần "SAU KHI FIX" để xác nhận

### Sau Fix
- [ ] Chạy lại CHECK script để xác minh
- [ ] Phong.ddd xoá cache & đăng nhập lại
- [ ] Test bấm nút "Xác nhận phiếu lương"
- [ ] Kiểm tra status thay đổi thành "Đã xác nhận"

---

**Cảm ơn bạn đã cẩn thận & kiểm tra trước khi fix! 🙏**

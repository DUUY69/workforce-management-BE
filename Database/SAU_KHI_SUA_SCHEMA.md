# 🔧 Sửa Lỗi Schema - Chạy Lại

## 🐛 Lỗi Gặp Phải
```
Invalid column name "Code"
Invalid column name "Role"
Invalid column name "Status"
Invalid column name "NetSalary"
```

## ✅ Đã Sửa
Script đã được cập nhật sử dụng schema thực tế:

### ❌ → ✅ Thay Đổi
| ❌ Sai | ✅ Đúng | Ghi Chú |
|---|---|---|
| `e.Code` | `e.EmployeeCode` | Cột trong Employees |
| `e.Role` | ❌ Xóa | Không có trong schema |
| `e.Status` | `e.IsActive` | Boolean active/inactive |
| `pd.NetSalary` | `GrossSalary + Bonus + DeliveryAllowance - Deduction` | Calculated property |

---

## 🚀 Chạy Lại

### 📌 File 1: Kiểm Tra (An Toàn, Chỉ SELECT)
```
File: CHECK_PHONG_DDD_STATUS.sql
✅ Đã sửa schema
✅ Chạy được ngay
```

**Chạy trong SSMS:**
1. Mở file: `CHECK_PHONG_DDD_STATUS.sql`
2. F5 (Execute)
3. Xem kết quả

---

### 📌 File 2: Fix (Chỉ Chạy Nếu CHECK Có Kết Luận "CẦN FIX")
```
File: FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql
✅ Đã sửa tìm employee
✅ Chạy được ngay
```

**Chạy trong SSMS:**
1. Chạy CHECK script trước
2. Nếu kết luận "CẦN FIX" → Chạy file này
3. F5 (Execute)

---

## 📊 Kết Quả Dự Kiến

### ✅ Nếu Chạy Thành Công
```
✓ Tìm thấy phong.ddd - Employee ID: [số]

📊 THỐNG KÊ:
   Tổng phiếu lương: X
   - Đã duyệt (Approved/Paid): X
   Trạng thái xác nhận:
   - Pending: X ✓ Sẽ có button
   - None: X ✓ Sẽ có button
   - Confirmed: X ✓ Không cần button
   - AutoConfirmed: X ✓ Không cần button
   - Khác: X ❌ CẦN FIX

🔴 CẦN CHẠY FIX: Có X phiếu lương...
```

---

## ❌ Nếu Vẫn Có Lỗi

### Lỗi 1: "Không tìm thấy phong.ddd"
**Nguyên nhân:** Employee code khác

**Cách fix:**
1. Chạy query này trong SSMS:
```sql
SELECT * FROM Employees WHERE EmployeeCode LIKE '%phong%'
```
2. Xem code thực tế (VD: `phong_ddd`, `phong.ddd.1`, etc)
3. Sửa trong script: thay `phong.ddd` bằng code thực tế

---

### Lỗi 2: "Invalid column..."
**Nguyên nhân:** Schema khác lần nữa

**Cách fix:**
1. Chạy script kiểm tra schema:
```
File: SCAN_SCHEMA.sql
```
2. Xem tên cột thực tế
3. Báo tôi để sửa tiếp

---

## ✨ Hành Động Tiếp Theo

### 👉 Bước 1: Chạy CHECK
```sql
-- Mở file: CHECK_PHONG_DDD_STATUS.sql
-- Nhấn F5
```

### 👉 Bước 2: Kiểm Tra Kết Quả
- Nếu **"CẦN FIX"** → Bước 3
- Nếu **"KHÔNG CẦN FIX"** → Kiểm tra frontend/cache
- Nếu **lỗi** → Dùng SCAN_SCHEMA.sql

### 👉 Bước 3: Chạy FIX (Nếu Cần)
```sql
-- Mở file: FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql
-- Nhấn F5
```

### 👉 Bước 4: Kiểm Chứng
1. Chạy CHECK script lần nữa
2. Phong.ddd xoá cache & đăng nhập lại
3. Kiểm tra button

---

**Báo tôi kết quả CHECK script! 🚀**

using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>
/// Default CMS schema for standalone apply page (ungtuyen.unigroups.vn — ứng tuyển).
/// Stored in CareerPageSections.SectionKey = apply_form (ExtraJson).
/// Shares WorkforceManagement BE with chamcong (không nhúng trong app chấm công).
/// </summary>
public static class ApplyFormSchemaSeed
{
	public const string SectionKey = "apply_form";

	public const string DefaultExtraJson =
		"""
		{
		  "pageTitle": "ĐĂNG KÝ PHỎNG VẤN TẠI HỆ THỐNG CỬA HÀNG",
		  "pageSubtitle": "UNI GROUPS",
		  "logoUrl": "/logo/1.png",
		  "copyright": "Copyright © UNI Groups. All rights reserved.",
		  "submitLabel": "Hoàn thành",
		  "successMessage": "Đã gửi hồ sơ thành công. Chúng tôi sẽ liên hệ sớm.",
		  "shareUrl": "https://ungtuyen.unigroups.vn",
		  "intro": {
		    "enabled": true,
		    "heading": "DƯỚI ĐÂY LÀ NHỮNG VỊ TRÍ CHÚNG TÔI ĐANG TÌM KIẾM:",
		    "bodyHtml": "<p><strong>Nhân viên văn phòng và Quản lý cửa hàng:</strong><br/>+ Ứng tuyển trực tiếp <a href=\"#form\">TẠI ĐÂY</a></p><p><strong>Nhân viên cửa hàng</strong> (Phục vụ, Thu ngân, Pha chế, Bảo vệ,…):<br/>+ Ứng tuyển tại cửa hàng bạn muốn làm việc<br/>+ Hoặc đăng ký trực tiếp phía dưới</p>",
		    "contactHeading": "MỌI THẮC MẮC XIN LIÊN HỆ:",
		    "contactHtml": "<ol><li>Fanpage: UNI Groups Careers</li><li>Email: recruitment@unigroups.vn</li><li>Liên hệ trực tiếp tại các cửa hàng trên toàn quốc</li><li>Văn phòng: 74 Trường Sa, Phường 2, Quận Bình Thạnh, TP.HCM — Hotline: 0900 000 000</li></ol>",
		    "ctaLabel": "Đăng ký ngay bên dưới",
		    "ctaHref": "#form"
		  },
		  "provinces": [
		    "An Giang","Bà Rịa - Vũng Tàu","Bắc Giang","Bắc Kạn","Bạc Liêu","Bắc Ninh","Bến Tre","Bình Định","Bình Dương","Bình Phước","Bình Thuận","Cà Mau","Cần Thơ","Cao Bằng","Đà Nẵng","Đắk Lắk","Đắk Nông","Điện Biên","Đồng Nai","Đồng Tháp","Gia Lai","Hà Giang","Hà Nam","Hà Nội","Hà Tĩnh","Hải Dương","Hải Phòng","Hậu Giang","Hòa Bình","Hưng Yên","Khánh Hòa","Kiên Giang","Kon Tum","Lai Châu","Lâm Đồng","Lạng Sơn","Lào Cai","Long An","Nam Định","Nghệ An","Ninh Bình","Ninh Thuận","Phú Thọ","Phú Yên","Quảng Bình","Quảng Nam","Quảng Ngãi","Quảng Ninh","Quảng Trị","Sóc Trăng","Sơn La","Tây Ninh","Thái Bình","Thái Nguyên","Thanh Hóa","Thừa Thiên Huế","Tiền Giang","TP. Hồ Chí Minh","Trà Vinh","Tuyên Quang","Vĩnh Long","Vĩnh Phúc","Yên Bái"
		  ],
		  "educationLevels": [
		    "Tốt nghiệp THCS","Tốt nghiệp THPT","Trung cấp","Cao đẳng","Đại học","Sau đại học"
		  ],
		  "sections": [
		    {
		      "id": "personal",
		      "title": "1. Thông tin cá nhân",
		      "fields": [
		        { "key": "fullName", "label": "Họ và tên", "type": "text", "required": true, "mapTo": "fullName", "placeholder": "Nguyễn Văn A" },
		        { "key": "phone", "label": "Điện thoại", "type": "tel", "required": true, "mapTo": "phone", "placeholder": "0912345678" },
		        { "key": "dateOfBirth", "label": "Ngày sinh", "type": "date", "required": true, "mapTo": "dateOfBirth" },
		        { "key": "email", "label": "Email", "type": "email", "required": true, "mapTo": "email", "placeholder": "nguyenvana@gmail.com" },
		        { "key": "gender", "label": "Giới tính", "type": "radio", "required": true, "mapTo": "gender", "options": ["Nam", "Nữ"] },
		        { "key": "nationalId", "label": "CCCD/Mã định danh cá nhân", "type": "text", "required": true, "mapTo": "nationalId", "placeholder": "123456789" },
		        { "key": "province", "label": "Địa chỉ sinh sống hiện tại — Tỉnh/TP", "type": "select", "required": true, "optionsSource": "provinces", "placeholder": "Chọn Tỉnh/TP" },
		        { "key": "addressDetail", "label": "Địa chỉ chi tiết", "type": "text", "required": true, "placeholder": "123 Nguyễn Cơ Thạch, P.An Lợi Đông, Quận 2" },
		        { "key": "educationLevel", "label": "Trình độ văn hóa", "type": "select", "required": true, "mapTo": "educationLevel", "optionsSource": "educationLevels", "placeholder": "Chọn Trình độ học vấn" }
		      ]
		    },
		    {
		      "id": "apply",
		      "title": "2. Đăng ký ứng tuyển",
		      "fields": [
		        { "key": "currentJob", "label": "2.1 Công việc hiện tại của bạn là gì?", "type": "text", "required": true },
		        { "key": "desiredPosition", "label": "2.2 Bạn mong muốn ứng tuyển vị trí nào?", "type": "radio", "required": true, "options": ["Bảo vệ", "Bếp", "Tạp vụ", "Quản lý cửa hàng", "Thu ngân", "Phục vụ", "Pha chế", "Master Barista", "Master Barista Leader"] },
		        { "key": "desiredArea", "label": "2.3 Địa điểm bạn mong muốn làm việc? (Khu vực, Quận)", "type": "text", "required": true },
		        { "key": "storeProvince", "label": "2.4 Cửa hàng — Tỉnh/TP", "type": "select", "required": true, "optionsSource": "provinces", "placeholder": "Chọn Tỉnh/TP" },
		        { "key": "preferredStoreId", "label": "Cửa hàng mong muốn làm việc", "type": "store", "required": true, "mapTo": "preferredStoreId", "placeholder": "Chọn Cửa hàng" },
		        { "key": "workShifts", "label": "2.5 Thời gian bạn đăng ký làm việc?", "type": "checkbox", "required": true, "options": ["Ca A (6:30 - 15:00)", "Ca B (14:30 - 23:00)", "Ca 4 - 6 tiếng buổi sáng", "Ca 4 - 6 tiếng buổi chiều", "Ca linh hoạt ( trên 4 tiếng/1 ca )", "Ca C: 23:00 – 6:00 (Sân bay)"] },
		        { "key": "daysPerWeek", "label": "2.6 Số ngày bạn có thể đi làm trong tuần?", "type": "radio", "required": true, "options": ["dưới 4 ngày", "4 ngày", "5 ngày", "6 ngày", "7 ngày"] },
		        { "key": "tetAvailability", "label": "2.7 Bạn có thể làm việc vào dịp Tết Nguyên Đán không?", "type": "radio", "required": true, "options": ["Có thể làm Tết", "Không thể làm Tết"] },
		        { "key": "startDate", "label": "2.8 Khi nào bạn có thể bắt đầu công việc?", "type": "date", "required": true },
		        { "key": "recruitChannel", "label": "2.9 Bạn biết đến tin tuyển dụng từ kênh nào?", "type": "radio", "required": true, "options": ["Fanpage", "Tiktok", "Vieclam24h", "ChoTot", "Linkedin", "Career Day", "Job Fair", "Tại cửa hàng", "Khác"] },
		        { "key": "recruitChannelOther", "label": "Tên kênh tuyển dụng khác", "type": "text", "required": false, "placeholder": "VD: CareerBuilder", "showWhen": { "field": "recruitChannel", "equals": "Khác" } },
		        { "key": "workedBefore", "label": "2.10 Bạn có từng làm việc ở hệ thống trước đây chưa?", "type": "radio", "required": true, "options": ["Chưa", "Có"] }
		      ]
		    }
		  ]
		}
		""";

	public static async Task EnsureAsync(IServiceProvider services)
	{
		using var scope = services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
		if (!await db.Database.CanConnectAsync()) return;

		try { _ = await db.CareerPageSections.AnyAsync(); }
		catch { return; }

		var row = await db.CareerPageSections.FirstOrDefaultAsync(s => s.SectionKey == SectionKey);
		if (row == null)
		{
			db.CareerPageSections.Add(new CareerPageSection
			{
				SectionKey = SectionKey,
				Title = "Form đăng ký phỏng vấn",
				Subtitle = "CMS — trang tuyendung",
				Content = null,
				ExtraJson = DefaultExtraJson,
				SortOrder = 100,
				IsActive = true,
				UpdatedAt = DateTime.UtcNow
			});
			await db.SaveChangesAsync();
			return;
		}

		if (string.IsNullOrWhiteSpace(row.ExtraJson))
		{
			row.ExtraJson = DefaultExtraJson;
			row.UpdatedAt = DateTime.UtcNow;
			await db.SaveChangesAsync();
			return;
		}

		// Bổ sung khối giới thiệu nếu schema cũ chưa có
		if (!row.ExtraJson.Contains("\"intro\"", StringComparison.Ordinal))
		{
			try
			{
				using var defDoc = System.Text.Json.JsonDocument.Parse(DefaultExtraJson);
				using var curDoc = System.Text.Json.JsonDocument.Parse(row.ExtraJson);
				var merged = new Dictionary<string, System.Text.Json.JsonElement>();
				foreach (var p in curDoc.RootElement.EnumerateObject())
					merged[p.Name] = p.Value.Clone();
				if (defDoc.RootElement.TryGetProperty("intro", out var introEl))
					merged["intro"] = introEl.Clone();
				if (defDoc.RootElement.TryGetProperty("shareUrl", out var shareEl) && !merged.ContainsKey("shareUrl"))
					merged["shareUrl"] = shareEl.Clone();
				row.ExtraJson = System.Text.Json.JsonSerializer.Serialize(merged);
				row.UpdatedAt = DateTime.UtcNow;
				await db.SaveChangesAsync();
			}
			catch { /* keep existing */ }
		}
	}
}

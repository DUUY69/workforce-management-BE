using System;

namespace WorkforceManagement.Api.Data;

/// <summary>
/// Lịch sử nhận diện khuôn mặt do AI camera ghi nhận (đã được điều tiết tần suất ở AI
/// để không làm phình dữ liệu). Dùng để admin/quản lý xem lại từng nhân viên đã được
/// camera nhận diện lúc nào, ở cửa hàng nào, với độ tin cậy bao nhiêu.
/// </summary>
public class FaceRecognitionLog
{
	public long Id { get; set; }

	public int EmployeeId { get; set; }

	public int? StoreId { get; set; }

	/// <summary>Độ tin cậy nhận diện (0–100).</summary>
	public decimal Confidence { get; set; }

	public DateTime RecognizedAt { get; set; }

	public Employee Employee { get; set; }

	public Store Store { get; set; }
}

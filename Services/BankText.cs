using System.Globalization;
using System.Linq;
using System.Text;

namespace WorkforceManagement.Api.Services;

/// <summary>Chuẩn hóa text ngân hàng: HOA, không dấu (VD: Á Châu → A CHAU).</summary>
public static class BankText
{
	public static string? ToUpperNoAccent(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw)) return null;
		string s = raw.Trim()
			.Normalize(NormalizationForm.FormD)
			.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
			.Aggregate(new StringBuilder(), (sb, c) => sb.Append(c))
			.ToString()
			.Replace("đ", "d", System.StringComparison.Ordinal)
			.Replace("Đ", "D", System.StringComparison.Ordinal);
		s = System.Text.RegularExpressions.Regex.Replace(s, @"[^a-zA-Z0-9\s./'\-]", "");
		s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
		return string.IsNullOrEmpty(s) ? null : s.ToUpperInvariant();
	}
}

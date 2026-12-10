using System;

namespace WorkforceManagement.Api.Data;

public class PayrollDetailAllowance
{
	public int Id { get; set; }

	public int PayrollDetailId { get; set; }

	public string Code { get; set; } = "DELIVERY";

	public string Name { get; set; } = "Giao hàng";

	public string CalculationType { get; set; } = "PerUnit";

	public decimal Quantity { get; set; }

	public decimal UnitPrice { get; set; } = 8000;

	public decimal Amount { get; set; }

	public string? Note { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

	public PayrollDetail PayrollDetail { get; set; } = null!;
}


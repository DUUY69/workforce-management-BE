using System.Collections.Generic;

namespace WorkforceManagement.Api.Models.Store;

public class BulkAssignStoreManagerDto
{
    public int? ManagerEmployeeId { get; set; }

    public List<int>? ManagerEmployeeIds { get; set; }

    public string? Mode { get; set; }

    public List<int> StoreIds { get; set; } = new();
}

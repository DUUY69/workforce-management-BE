using System.Collections.Generic;

namespace WorkforceManagement.Api.Models.Store;

public class SetManagerStoresDto
{
	public List<int> StoreIds { get; set; } = new();
}

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using WorkforceManagement.Api.Models;

namespace WorkforceManagement.Api.Middleware;

/// <summary>
/// Xác thực bằng API key cho các endpoint máy-gọi-máy (service AI camera).
/// Client gửi header "X-Api-Key". So với cấu hình "FaceAi:ApiKey".
/// Dùng kèm [AllowAnonymous] để bỏ qua JWT.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class ApiKeyAuthorizeAttribute : Attribute, IAsyncActionFilter
{
	public const string HeaderName = "X-Api-Key";

	public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
	{
		var config = context.HttpContext.RequestServices.GetService(typeof(IConfiguration)) as IConfiguration;
		var configured = config?["FaceAi:ApiKey"];

		if (string.IsNullOrWhiteSpace(configured))
		{
			context.Result = new ObjectResult(ApiResponse.Fail("Chưa cấu hình FaceAi:ApiKey trên máy chủ."))
			{
				StatusCode = 503
			};
			return;
		}

		if (!context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var provided)
			|| !string.Equals(provided.ToString(), configured, StringComparison.Ordinal))
		{
			context.Result = new ObjectResult(ApiResponse.Fail("API key không hợp lệ."))
			{
				StatusCode = 401
			};
			return;
		}

		await next();
	}
}

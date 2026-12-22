using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using WorkforceManagement.Api.Models;

namespace WorkforceManagement.Api.Middleware;

public class ExceptionMiddleware
{
	private readonly RequestDelegate _next;

	private readonly ILogger<ExceptionMiddleware> _logger;

	public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
	{
		_next = next;
		_logger = logger;
	}

	public async Task InvokeAsync(HttpContext context)
	{
		try
		{
			await _next(context);
		}
        catch (WorkforceManagement.Api.Services.TrainingException ex)
        {
            context.Response.StatusCode = ex.StatusCode;
            await context.Response.WriteAsJsonAsync(ApiResponse.Fail(ex.Message));
        }
        catch (WorkforceManagement.Api.Services.SalaryChangeException ex)
        {
            context.Response.StatusCode = ex.StatusCode;
            await context.Response.WriteAsJsonAsync(ApiResponse.Fail(ex.Message));
        }
        catch (WorkforceManagement.Api.Services.AttendanceAdjustmentException ex)
        {
            context.Response.StatusCode = ex.StatusCode;
            await context.Response.WriteAsJsonAsync(ApiResponse.Fail(ex.Message));
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (
            ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }
            || ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            _logger.LogWarning(ex, "Conflicting concurrent update");
            context.Response.StatusCode = 409;
            await context.Response.WriteAsJsonAsync(ApiResponse.Fail("Dữ liệu đã được cập nhật hoặc có yêu cầu trùng. Vui lòng tải lại."));
        }
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
			context.Response.StatusCode = 500;
			context.Response.ContentType = "application/json";
			ApiResponse value = ApiResponse.Fail("Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.");
			await context.Response.WriteAsync(JsonSerializer.Serialize(value, new JsonSerializerOptions
			{
				PropertyNamingPolicy = JsonNamingPolicy.CamelCase
			}));
		}
	}
}

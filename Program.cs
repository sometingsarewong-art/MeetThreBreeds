using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSingleton<IListingStore, ListingStore>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var limits = builder.Configuration.GetRequiredSection("RateLimiting");
var reads = limits.GetValue<int>("ReadsPerMinute");
var writes = limits.GetValue<int>("WritesPerMinute");
if (reads <= 0 || writes <= 0)
	throw new InvalidOperationException("Rate limits must be positive integers.");

builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
	options.OnRejected = (context, _) =>
	{
		if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
		{
			context.HttpContext.Response.Headers.RetryAfter =
			Math.Ceiling(delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);
		}
		return ValueTask.CompletedTask;
	};

	options.AddPolicy("Api", context =>
	{
		var method = context.Request.Method;
		var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);
		var ip = context.Connection.RemoteIpAddress;
		if (ip?.IsIPv4MappedToIPv6 == true)
			ip = ip.MapToIPv4();

		return RateLimitPartition.GetFixedWindowLimiter((ip, isRead), _ =>
		new FixedWindowRateLimiterOptions
		{
			PermitLimit = isRead ? reads : writes,
			Window = TimeSpan.FromMinutes(1),
			QueueLimit = 0
		});
	});
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
	app.MapScalarApiReference(options => options.WithTheme(ScalarTheme.Mars));
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers().RequireRateLimiting("Api");

app.Run();

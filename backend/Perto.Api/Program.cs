using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Perto.Api;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default não configurada");
var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret não configurado");
if (Encoding.UTF8.GetByteCount(jwtSecret) < 32)
    throw new InvalidOperationException("Jwt:Secret deve ter pelo menos 32 bytes");

builder.Services.AddDbContext<PertoDb>(o => o.UseNpgsql(connection));
builder.Services.AddCors(o => o.AddPolicy("frontend", p => p
    .WithOrigins(builder.Configuration["Frontend:Origin"] ?? "http://localhost:5173")
    .AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters {
        ValidateIssuer = true, ValidateAudience = true, ValidateIssuerSigningKey = true,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
        ValidIssuer = "Perto", ValidAudience = "PertoWeb",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
    });
builder.Services.AddAuthorization();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.UseCors("frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");

// MVP development uses EnsureCreated; replace with EF migrations before production upgrades.
using (var scope = app.Services.CreateScope()) {
    var db = scope.ServiceProvider.GetRequiredService<PertoDb>();
    await db.Database.EnsureCreatedAsync();
}

Guid GetUserId(ClaimsPrincipal p) => Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
string CreateToken(User user) {
    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));
    var claims = new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Name) };
    var token = new JwtSecurityToken("Perto", "PertoWeb", claims, expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
    return new JwtSecurityTokenHandler().WriteToken(token);
}

app.MapPost("/api/auth/register", async (RegisterRequest req, PertoDb db) => {
    var email = req.Email.Trim().ToLowerInvariant();
    if (req.Name.Trim().Length < 2 || email.Length > 200 || !email.Contains('@') || req.Password.Length < 10)
        return Results.BadRequest(new { error = "Nome, e-mail e senha (mínimo 10 caracteres) obrigatórios." });
    if (await db.Users.AnyAsync(u => u.Email == email)) return Results.Conflict(new { error = "E-mail já cadastrado." });
    var user = new User { Name = req.Name.Trim(), Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password) };
    db.Users.Add(user);
    await db.SaveChangesAsync();
    return Results.Ok(new { token = CreateToken(user), user = new { user.Id, user.Name, user.Email } });
});
app.MapPost("/api/auth/login", async (LoginRequest req, PertoDb db) => {
    var email = req.Email.Trim().ToLowerInvariant();
    var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
    if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
        return Results.Unauthorized();
    return Results.Ok(new { token = CreateToken(user), user = new { user.Id, user.Name, user.Email } });
});

app.MapGet("/api/me", async (ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    return await db.Users.Where(u => u.Id == id).Select(u => new {u.Id, u.Name, u.Email}).FirstOrDefaultAsync() is { } user
        ? Results.Ok(user) : Results.NotFound();
}).RequireAuthorization();

app.MapGet("/api/plans", async (ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    return await db.Plans.Where(p => p.Members.Any(m => m.UserId == id))
        .OrderByDescending(p => p.CreatedAt)
        .Select(p => new { p.Id, p.Title, p.Description, p.EventDate, p.InviteCode, MemberCount = p.Members.Count, ItemCount = p.Items.Count })
        .ToListAsync();
}).RequireAuthorization();

app.MapPost("/api/plans", async (PlanRequest req, ClaimsPrincipal principal, PertoDb db) => {
    if (string.IsNullOrWhiteSpace(req.Title) || req.Title.Length > 120) return Results.BadRequest(new { error = "Título inválido." });
    var userId = GetUserId(principal);
    var plan = new Plan { Title = req.Title.Trim(), Description = req.Description?.Trim(), EventDate = req.EventDate,
        OwnerId = userId, InviteCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(5)).ToLowerInvariant() };
    plan.Members.Add(new PlanMember { PlanId = plan.Id, UserId = userId });
    db.Plans.Add(plan);
    await db.SaveChangesAsync();
    return Results.Created($"/api/plans/{plan.Id}", new { plan.Id, plan.Title, plan.InviteCode });
}).RequireAuthorization();

app.MapPost("/api/plans/join/{inviteCode}", async (string inviteCode, ClaimsPrincipal principal, PertoDb db) => {
    var p = await db.Plans.FirstOrDefaultAsync(x => x.InviteCode == inviteCode.ToLowerInvariant());
    if (p is null) return Results.NotFound(new { error = "Convite não encontrado." });
    var userId = GetUserId(principal);
    if (!await db.Members.AnyAsync(m => m.PlanId == p.Id && m.UserId == userId)) {
        db.Members.Add(new PlanMember { PlanId = p.Id, UserId = userId });
        await db.SaveChangesAsync();
    }
    return Results.Ok(new { p.Id, p.Title });
}).RequireAuthorization();

app.MapGet("/api/plans/{planId:guid}", async (Guid planId, ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    var p = await db.Plans.AsNoTracking().Where(p => p.Id == planId && p.Members.Any(m => m.UserId == id))
        .Include(p => p.Members).ThenInclude(m => m.User).Include(p => p.Items).Include(p => p.Expenses)
        .FirstOrDefaultAsync();
    if (p is null) return Results.NotFound();
    var members = p.Members.Select(m => new { m.UserId, m.User.Name }).ToArray();
    var total = p.Expenses.Sum(x => x.Amount);
    // Cent-based split is deterministic and sums to exactly the total amount.
    var sorted = p.Members.OrderBy(m => m.UserId).ToArray();
    var shares = SplitCalculator.Calculate(total, sorted.Select(m => m.UserId).ToArray());
    var balances = sorted.Select(m => new {
        m.UserId, m.User.Name,
        Paid = p.Expenses.Where(x => x.PaidByUserId == m.UserId).Sum(x => x.Amount),
        Owes = shares[m.UserId],
        Balance = p.Expenses.Where(x => x.PaidByUserId == m.UserId).Sum(x => x.Amount) - shares[m.UserId]
    });
    return Results.Ok(new { p.Id, p.Title, p.Description, p.EventDate, p.InviteCode, p.OwnerId,
        Members = members,
        Items = p.Items.OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Done, x.AssignedToUserId }),
        Expenses = p.Expenses.OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.Description, x.Amount, x.PaidByUserId }),
        TotalExpenses = total, Balances = balances });
}).RequireAuthorization();

app.MapPost("/api/plans/{planId:guid}/items", async (Guid planId, ItemRequest req, ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    if (!await db.Members.AnyAsync(m => m.PlanId == planId && m.UserId == id)) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 150) return Results.BadRequest(new {error="Item inválido."});
    var item = new PlanItem { PlanId = planId, Name = req.Name.Trim() };
    db.Items.Add(item); await db.SaveChangesAsync();
    return Results.Created($"/api/plans/{planId}/items/{item.Id}", new { item.Id, item.Name, item.Done });
}).RequireAuthorization();

app.MapPatch("/api/plans/{planId:guid}/items/{itemId:guid}", async (Guid planId, Guid itemId, ToggleRequest req, ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    if (!await db.Members.AnyAsync(m => m.PlanId == planId && m.UserId == id)) return Results.NotFound();
    var item = await db.Items.FirstOrDefaultAsync(i => i.Id == itemId && i.PlanId == planId);
    if (item is null) return Results.NotFound();
    item.Done = req.Done;
    await db.SaveChangesAsync();
    return Results.Ok(new { item.Id, item.Done });
}).RequireAuthorization();

app.MapDelete("/api/plans/{planId:guid}/items/{itemId:guid}", async (Guid planId, Guid itemId, ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    if (!await db.Members.AnyAsync(m => m.PlanId == planId && m.UserId == id)) return Results.NotFound();
    var item = await db.Items.FirstOrDefaultAsync(i => i.Id == itemId && i.PlanId == planId);
    if (item is null) return Results.NotFound();
    db.Items.Remove(item); await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();

app.MapPost("/api/plans/{planId:guid}/expenses", async (Guid planId, ExpenseRequest req, ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    if (!await db.Members.AnyAsync(m => m.PlanId == planId && m.UserId == id)) return Results.NotFound();
    if (req.Amount <= 0 || req.Amount > 1000000 || decimal.Round(req.Amount, 2) != req.Amount ||
        string.IsNullOrWhiteSpace(req.Description) || req.Description.Length > 150)
        return Results.BadRequest(new { error="Descrição e valor monetário válido são obrigatórios." });
    var payer = req.PaidByUserId ?? id;
    if (!await db.Members.AnyAsync(m => m.PlanId == planId && m.UserId == payer))
        return Results.BadRequest(new {error="Pagador precisa participar do plano."});
    var expense = new Expense { PlanId = planId, Description = req.Description.Trim(), Amount = req.Amount, PaidByUserId = payer };
    db.Expenses.Add(expense); await db.SaveChangesAsync();
    return Results.Created($"/api/plans/{planId}/expenses/{expense.Id}", new { expense.Id, expense.Description, expense.Amount });
}).RequireAuthorization();

app.MapDelete("/api/plans/{planId:guid}/expenses/{expenseId:guid}", async (Guid planId, Guid expenseId, ClaimsPrincipal principal, PertoDb db) => {
    var id = GetUserId(principal);
    var plan = await db.Plans.FirstOrDefaultAsync(p => p.Id == planId && p.OwnerId == id);
    if (plan is null) return Results.NotFound();
    var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == expenseId && e.PlanId == planId);
    if (expense is null) return Results.NotFound();
    db.Expenses.Remove(expense); await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();

// Meta webhook handshake. Requires META_VERIFY_TOKEN and META_APP_SECRET.
app.MapGet("/api/whatsapp/webhook", (HttpRequest req, IConfiguration cfg) => {
    var mode = req.Query["hub.mode"].ToString();
    var token = req.Query["hub.verify_token"].ToString();
    var challenge = req.Query["hub.challenge"].ToString();
    var expected = cfg["Meta:VerifyToken"];
    if (mode != "subscribe" || string.IsNullOrEmpty(expected) ||
        !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(expected)))
        return Results.Forbid();
    return Results.Text(challenge, "text/plain");
});
app.MapPost("/api/whatsapp/webhook", async (HttpRequest req, IConfiguration cfg, ILogger<Program> log) => {
    var secret = cfg["Meta:AppSecret"];
    var signature = req.Headers["X-Hub-Signature-256"].ToString();
    if (string.IsNullOrEmpty(secret) || !signature.StartsWith("sha256=", StringComparison.Ordinal)) return Results.Unauthorized();
    using var ms = new MemoryStream();
    await req.Body.CopyToAsync(ms);
    if (ms.Length > 1024 * 1024) return Results.StatusCode(413);
    var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), ms.ToArray());
    byte[] given;
    try { given = Convert.FromHexString(signature[7..]); } catch (FormatException) { return Results.Unauthorized(); }
    if (!CryptographicOperations.FixedTimeEquals(expected, given)) return Results.Unauthorized();
    using var json = JsonDocument.Parse(ms.ToArray());
    // Never log raw message content or phone numbers. Queue verified events for processing in a future release.
    log.LogInformation("Evento de webhook WhatsApp validado com assinatura.");
    return Results.Ok(new { status = "received" });
});

app.Run();

public record RegisterRequest(string Name, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record PlanRequest(string Title, string? Description, DateTime? EventDate);
public record ItemRequest(string Name);
public record ToggleRequest(bool Done);
public record ExpenseRequest(string Description, decimal Amount, Guid? PaidByUserId);
public partial class Program { }

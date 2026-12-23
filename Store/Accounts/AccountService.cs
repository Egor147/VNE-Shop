using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

public sealed class LoginForm
{
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, StringLength(128)] public string Password { get; set; } = "";
    [StringLength(100)] public string? Name { get; set; }
    public bool Register { get; set; }
}

public sealed class AccountService(ShopDb db, IPasswordHasher<Member> hasher)
{
    /// <summary>Bootstrap is create-only. Never elevate or reset an existing member.</summary>
    public async Task StageInitialAdminAsync(string? address, string? password)
    {
        if (string.IsNullOrWhiteSpace(address) || password is not { Length: >= 12 and <= 128 }) return;
        var email = NormalizeEmail(address);
        if (await db.Members.AnyAsync(m => m.Email == email)) return;
        AddMember(email, "Администратор", password, admin: true);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private Member AddMember(string email, string name, string password, bool admin = false)
    {
        var member = new Member { Email = email, Name = name, Admin = admin };
        member.Hash = hasher.HashPassword(member, password);
        db.Members.Add(member);
        return member;
    }

    public async Task<Member?> AuthenticateAsync(LoginForm form, CancellationToken token)
    {
        var email = NormalizeEmail(form.Email);
        var member = await db.Members.SingleOrDefaultAsync(m => m.Email == email, token);
        if (form.Register)
        {
            if (member != null || form.Password.Length < 10 || string.IsNullOrWhiteSpace(form.Name))
                return null;
            member = AddMember(email, form.Name.Trim(), form.Password);
            await db.SaveChangesAsync(token);
            return member;
        }

        if (member == null) return null;
        var result = hasher.VerifyHashedPassword(member, member.Hash, form.Password);
        if (result == PasswordVerificationResult.Failed) return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            member.Hash = hasher.HashPassword(member, form.Password);
            await db.SaveChangesAsync(token);
        }
        return member;
    }

    public async Task<bool> ToggleAdminAsync(int actorId, int memberId, CancellationToken token)
    {
        if (actorId == memberId) return false;
        var member = await db.Members.FindAsync([memberId], token);
        if (member == null) return false;
        member.Admin = !member.Admin;
        await db.SaveChangesAsync(token);
        return true;
    }
}

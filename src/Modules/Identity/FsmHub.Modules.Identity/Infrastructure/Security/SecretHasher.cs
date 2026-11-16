using System.Security.Cryptography;
using System.Text;
using FsmHub.Infrastructure.Security;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Identity.Infrastructure.Security;

internal sealed class SecretHasher(IOptions<SecurityOptions> options) : ISecretHasher
{
    private readonly byte[] _codeKey = Encoding.UTF8.GetBytes(options.Value.CodeHashKey);

    public string GenerateCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public string GenerateToken() => SecretHashing.RandomUrlSafeToken(32);

    /// <summary>
    /// Un code à 6 chiffres n'a qu'un million de valeurs : un simple SHA-256 se casserait instantanément
    /// en cas de fuite de la base. HMAC avec une clé serveur + liaison à l'utilisateur et à l'usage.
    /// </summary>
    public string HashCode(Guid userId, TokenPurpose purpose, string code) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(_codeKey, Encoding.UTF8.GetBytes($"{purpose}:{userId:N}:{code}")));

    public string HashToken(string token) => SecretHashing.Sha256Hex(token);
}

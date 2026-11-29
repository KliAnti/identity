using Identity.Features.Authentication;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Models.User;
using Microsoft.AspNetCore.Identity;
using IdentityGrpcServiceBase = global::identity.Grpc.Identity.IdentityBase;

namespace Identity.Services;

/// <summary>
/// Реализует методы gRPC-сервиса Identity.
/// </summary>
public sealed partial class IdentityService : IdentityGrpcServiceBase
{
    private readonly ILogger<IdentityService> _logger;
    private readonly UserManager<UserModel> _userManager;
    private readonly IdentityDbContext _dbContext;
    private readonly SessionRevocationService _sessionRevocation;

    public IdentityService(
        ILogger<IdentityService> logger,
        UserManager<UserModel> userManager,
        IdentityDbContext dbContext,
        SessionRevocationService sessionRevocation)
    {
        _logger = logger;
        _userManager = userManager;
        _dbContext = dbContext;
        _sessionRevocation = sessionRevocation;
    }
}

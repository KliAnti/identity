using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using identity.Grpc;
using Identity.Features.Authorization;
using Identity.Features.Authentication;
using Identity.Features.Devices.Bootstrap;
using Identity.Features.Devices.Registration;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Models.User;
using IdentityGrpcServiceBase = global::identity.Grpc.Identity.IdentityBase;
using Microsoft.AspNetCore.Identity;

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
    private readonly IDeviceRegistrationCodeService _deviceRegistrationCodeService;
    private readonly IDeviceBootstrapService _deviceBootstrapService;
    private readonly TimeProvider _timeProvider;

    public IdentityService(
        ILogger<IdentityService> logger,
        UserManager<UserModel> userManager,
        IdentityDbContext dbContext,
        SessionRevocationService sessionRevocation,
        IDeviceRegistrationCodeService deviceRegistrationCodeService,
        IDeviceBootstrapService deviceBootstrapService,
        TimeProvider timeProvider)
    {
        _logger = logger;
        _userManager = userManager;
        _dbContext = dbContext;
        _sessionRevocation = sessionRevocation;
        _deviceRegistrationCodeService = deviceRegistrationCodeService;
        _deviceBootstrapService = deviceBootstrapService;
        _timeProvider = timeProvider;
    }
}

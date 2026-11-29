using System.ComponentModel.DataAnnotations;
using Grpc.Core;
using identity.Grpc;
using Identity.Infrastructure.Persistence.Models.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RegistrationRpcRequest = identity.Grpc.RegisterRequest;
using RegistrationRpcResponse = identity.Grpc.RegisterResponse;

namespace Identity.Services;

public sealed partial class IdentityService
{
    private static readonly EmailAddressAttribute EmailAddressValidator = new();

    /// <summary>Создаёт пользовательскую учётную запись.</summary>
    [AllowAnonymous]
    public override async Task<RegistrationRpcResponse> Register(
        RegistrationRpcRequest request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 256 || !EmailAddressValidator.IsValid(email))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "A valid email address is required."));

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length > 1024)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "A password between 1 and 1024 characters is required."));

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
            throw new RpcException(new Status(StatusCode.AlreadyExists, "email_already_registered"));

        var user = new UserModel
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = _userManager.NormalizeEmail(email) ?? email.ToUpperInvariant(),
            EmailConfirmed = true
        };

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(context.CancellationToken);

        try
        {
            var result = await _userManager.CreateAsync(user, request.Password);
            if (!result.Succeeded)
                throw new RpcException(new Status(StatusCode.InvalidArgument, FormatIdentityErrors(result)));

            var roleResult = await _userManager.AddToRoleAsync(user, "user");
            if (!roleResult.Succeeded)
                throw new RpcException(new Status(StatusCode.InvalidArgument, FormatIdentityErrors(roleResult)));

            await transaction.CommitAsync(context.CancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            throw new RpcException(new Status(StatusCode.AlreadyExists, "email_already_registered"));
        }

        return new RegistrationRpcResponse { UserId = user.Id.ToString(), Email = user.Email };
    }

    private static string FormatIdentityErrors(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
}

using LiberationFleet.Server.Application.Common.Interfaces;
using LiberationFleet.Server.Application.Common.Interfaces.Persistence;
using LiberationFleet.Server.Application.Features.Auth.Contracts;
using LiberationFleet.Server.Application.Features.Security;
using LiberationFleet.Server.Application.Features.Security.Commands.RecordLoginAttempt;
using LiberationFleet.Server.Application.Services;
using LiberationFleet.Server.Domain.Enums;
using MediatR;

namespace LiberationFleet.Server.Application.Features.Auth.Commands.Login;

public class LoginCommandHandler : IRequestHandler<LoginCommand, LoginResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly ISecurityRepository _securityRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IEmailMfaService _emailMfaService;
    private readonly IMediator _mediator;
    private readonly ILogger<LoginCommandHandler> _logger;

    public LoginCommandHandler(
        IUserRepository userRepository,
        ISecurityRepository securityRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IEmailMfaService emailMfaService,
        IMediator mediator,
        ILogger<LoginCommandHandler> logger)
    {
        _userRepository = userRepository;
        _securityRepository = securityRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _emailMfaService = emailMfaService;
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<LoginResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var normalizedIdentifier = request.UsernameOrEmail.Trim();
        var user = await _userRepository.GetByEmailOrUsernameAsync(normalizedIdentifier, cancellationToken);
        var credentialsValid = user is not null
            && !user.IsUnclaimedPlaceholder
            && _passwordHasher.Verify(request.Password, user.PasswordHash);

        if (!credentialsValid)
        {
            await _mediator.Send(new RecordLoginAttemptCommand(
                user?.Id,
                normalizedIdentifier,
                Success: false,
                request.DeviceId,
                request.DeviceName,
                request.UserAgent), cancellationToken);

            return new LoginResponse
            {
                Success = false,
                Message = "Invalid credentials"
            };
        }

        if (!user!.IsActive)
        {
            return new LoginResponse
            {
                Success = false,
                Message = "This account has been frozen pending a safety review."
            };
        }

        if (!string.IsNullOrWhiteSpace(request.DeviceId))
        {
            var device = await _securityRepository.GetDeviceByDeviceIdAsync(user!.Id, request.DeviceId.Trim(), cancellationToken);
            if (device?.IsBlocked == true)
            {
                return new LoginResponse
                {
                    Success = false,
                    Message = "This device has been blocked from signing in."
                };
            }
        }

        if (user.TwoFactorEnabled)
        {
            var mfa = await _emailMfaService.CreateAndSendAsync(
                user,
                EmailMfaPurpose.Login,
                request.DeviceId,
                request.DeviceName,
                request.UserAgent,
                cancellationToken);

            if (!mfa.Success || string.IsNullOrWhiteSpace(mfa.ChallengeToken))
            {
                return new LoginResponse
                {
                    Success = false,
                    Message = mfa.Message
                };
            }

            _logger.LogInformation("MFA challenge issued for user: {Email}", user.Email);

            return new LoginResponse
            {
                Success = true,
                RequiresMfa = true,
                MfaChallengeToken = mfa.ChallengeToken,
                Message = mfa.Message
            };
        }

        return await CompleteLoginAsync(user, normalizedIdentifier, request.DeviceId, request.DeviceName, request.UserAgent, cancellationToken);
    }

    private async Task<LoginResponse> CompleteLoginAsync(
        Domain.Entities.User user,
        string usernameOrEmail,
        string? deviceId,
        string? deviceName,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        user.LastLoginAt = DateTime.UtcNow;
        user.FailedLoginAttempts = 0;
        user.LastFailedLoginAt = null;
        await _userRepository.UpdateAsync(user, cancellationToken);

        await _mediator.Send(new RecordLoginAttemptCommand(
            user.Id,
            usernameOrEmail,
            Success: true,
            deviceId,
            deviceName,
            userAgent), cancellationToken);

        int? registeredDevicePk = null;
        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            var device = await _securityRepository.GetDeviceByDeviceIdAsync(user.Id, deviceId.Trim(), cancellationToken);
            registeredDevicePk = device?.Id;
        }

        SecurityStampHelper.EnsureStamp(user);
        await _userRepository.UpdateAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User logged in: {Email}", user.Email);

        return new LoginResponse
        {
            Success = true,
            Message = "Login successful",
            Token = _tokenService.GenerateJwtToken(user, registeredDevicePk),
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email
            }
        };
    }
}

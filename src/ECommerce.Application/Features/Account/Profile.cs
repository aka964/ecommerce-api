using ECommerce.Application.Abstractions;
using ECommerce.Application.Features.Auth;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Account;

public sealed record GetMyProfileQuery : IQuery<Result<ProfileDto>>;

public sealed class GetMyProfileHandler(IAccountReader reader, ICurrentUser currentUser)
    : IQueryHandler<GetMyProfileQuery, Result<ProfileDto>>
{
    public async ValueTask<Result<ProfileDto>> Handle(GetMyProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await reader.GetProfileAsync(currentUser.RequiredId, cancellationToken);
        return profile is null ? UserErrors.NotFound : profile;
    }
}

public sealed record UpdateProfileCommand(string FirstName, string LastName) : ICommand<Result>;

public sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(User.NameMaxLength);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(User.NameMaxLength);
    }
}

public sealed class UpdateProfileHandler(IUserRepository users, ICurrentUser currentUser, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProfileCommand, Result>
{
    public async ValueTask<Result> Handle(UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(currentUser.RequiredId, cancellationToken);
        if (user is null)
            return UserErrors.NotFound;

        var updated = user.UpdateProfile(command.FirstName, command.LastName);
        if (updated.IsFailure)
            return updated;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand<Result>;

public sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).SetValidator(new PasswordRules())
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must be different.");
    }
}

public sealed class ChangePasswordHandler(
    IUserRepository users,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<ChangePasswordCommand, Result>
{
    public async ValueTask<Result> Handle(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(currentUser.RequiredId, cancellationToken);
        if (user is null)
            return UserErrors.NotFound;
        if (!passwordHasher.Verify(command.CurrentPassword, user.PasswordHash))
            return UserErrors.InvalidCredentials;

        user.ChangePassword(passwordHasher.Hash(command.NewPassword), clock.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

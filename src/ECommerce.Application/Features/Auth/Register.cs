using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Auth;

public sealed record RegisterCommand(string Email, string Password, string FirstName, string LastName) : ICommand<Result<Guid>>;

public sealed class RegisterValidator : AbstractValidator<RegisterCommand>
{
    public RegisterValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(Domain.Users.Email.MaxLength);
        RuleFor(x => x.Password).SetValidator(new PasswordRules());
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(User.NameMaxLength);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(User.NameMaxLength);
    }
}

/// <summary>Shared password policy for registration and password changes.</summary>
public sealed class PasswordRules : AbstractValidator<string>
{
    public PasswordRules()
    {
        RuleFor(p => p)
            .NotEmpty().WithName("Password")
            .MinimumLength(10).WithMessage("Password must be at least 10 characters.")
            .MaximumLength(128).WithMessage("Password must be at most 128 characters.")
            .Matches("[A-Za-z]").WithMessage("Password must contain a letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");
    }
}

public sealed class RegisterHandler(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RegisterCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(RegisterCommand command, CancellationToken cancellationToken)
    {
        var email = Email.Create(command.Email);
        if (email.IsFailure)
            return email.Error;

        if (await users.EmailExistsAsync(email.Value, cancellationToken))
            return UserErrors.EmailTaken;

        var user = User.Register(
            email.Value, command.FirstName, command.LastName,
            passwordHasher.Hash(command.Password), UserRole.Customer, clock.GetUtcNow());
        if (user.IsFailure)
            return user.Error;

        users.Add(user.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.Value.Id.Value;
    }
}

using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Account;

public sealed record AddressInput(
    string Label, string RecipientName, string Phone, string Street, string City, string? State, string Country, string? PostalCode)
{
    public AddressDetails ToDetails() => new(Label, RecipientName, Phone, Street, City, State, Country, PostalCode);
}

public sealed class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(50);
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Street).NotEmpty().MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}

public sealed record AddAddressCommand(AddressInput Address) : ICommand<Result<Guid>>;

public sealed class AddAddressValidator : AbstractValidator<AddAddressCommand>
{
    public AddAddressValidator() => RuleFor(x => x.Address).NotNull().SetValidator(new AddressInputValidator());
}

public sealed class AddAddressHandler(IUserRepository users, ICurrentUser currentUser, IUnitOfWork unitOfWork)
    : ICommandHandler<AddAddressCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(AddAddressCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(currentUser.RequiredId, cancellationToken);
        if (user is null)
            return UserErrors.NotFound;

        var added = user.AddAddress(command.Address.ToDetails());
        if (added.IsFailure)
            return added.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return added.Value.Value;
    }
}

public sealed record UpdateAddressCommand(Guid AddressId, AddressInput Address) : ICommand<Result>;

public sealed class UpdateAddressValidator : AbstractValidator<UpdateAddressCommand>
{
    public UpdateAddressValidator() => RuleFor(x => x.Address).NotNull().SetValidator(new AddressInputValidator());
}

public sealed class UpdateAddressHandler(IUserRepository users, ICurrentUser currentUser, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateAddressCommand, Result>
{
    public async ValueTask<Result> Handle(UpdateAddressCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(currentUser.RequiredId, cancellationToken);
        if (user is null)
            return UserErrors.NotFound;

        // The address is looked up inside the caller's own account, so another user's id is simply "not found".
        var updated = user.UpdateAddress(new AddressId(command.AddressId), command.Address.ToDetails());
        if (updated.IsFailure)
            return updated;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record RemoveAddressCommand(Guid AddressId) : ICommand<Result>;

public sealed class RemoveAddressHandler(IUserRepository users, ICurrentUser currentUser, IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveAddressCommand, Result>
{
    public async ValueTask<Result> Handle(RemoveAddressCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(currentUser.RequiredId, cancellationToken);
        if (user is null)
            return UserErrors.NotFound;

        var removed = user.RemoveAddress(new AddressId(command.AddressId));
        if (removed.IsFailure)
            return removed;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

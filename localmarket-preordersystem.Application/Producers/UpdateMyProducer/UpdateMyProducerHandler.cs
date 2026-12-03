using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Application.Common.Validation;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Producers.UpdateMyProducer
{
    public sealed record UpdateMyProducerCommand(string Name, int? StallNumber = null);

    public static class UpdateMyProducerValidator
    {
        public static void Validate(UpdateMyProducerCommand c) => new ValidationBuilder()
            .Required(nameof(c.Name), c.Name, "Az árus nevének megadása kötelező.")
            .MaxLength(nameof(c.Name), c.Name, 100)
            .ThrowIfInvalid();
    }

    public sealed class UpdateMyProducerHandler(IProducerRepository producers, IAuditLogRepository audit, IUnitOfWork uow, ICurrentUserService currentUser)
    {
        public async Task<ProducerDto> HandleAsync(UpdateMyProducerCommand command, CancellationToken ct = default)
        {
            var producerId = currentUser.RequireProducerId();
            UpdateMyProducerValidator.Validate(command);
            var producer = await producers.GetByIdAsync(producerId, ct)
                ?? throw new NotFoundException("Az árus-profil nem található.");

            if (command.StallNumber is { } stall && stall != producer.StallNumber)
                throw new ForbiddenAccessException("A standszámot a piacvezető osztja ki a piac elrendezése alapján; ha módosítás kell, kérd tőle.");

            var before = producer.Name;
            producer.Rename(command.Name);
            await audit.RecordChangesAsync(currentUser, "ProducerUpdated", "Producer", producer.Id,
                new AuditChanges().Field("Name", before, producer.Name), ct);
            await uow.SaveChangesAsync(ct);
            return ProducerDto.From(producer);
        }
    }
}

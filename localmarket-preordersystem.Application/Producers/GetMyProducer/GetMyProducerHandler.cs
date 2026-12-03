using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;

namespace localmarket_preordersystem.Application.Producers.GetMyProducer
{
    public sealed class GetMyProducerHandler(IProducerRepository producers, ICurrentUserService currentUser)
    {
        public async Task<ProducerDto> HandleAsync(CancellationToken ct = default)
        {
            var producerId = currentUser.RequireProducerId();
            var producer = await producers.GetByIdAsync(producerId, ct)
                ?? throw new NotFoundException("Az árus-profil nem található.");
            return ProducerDto.From(producer);
        }
    }
}

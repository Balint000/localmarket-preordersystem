using localmarket_preordersystem.Application.Common.Exceptions;
using localmarket_preordersystem.Application.Common.Extensions;
using localmarket_preordersystem.Application.Common.Interfaces;
using localmarket_preordersystem.Domain.Entity;
using localmarket_preordersystem.Domain.ValueObject;

namespace localmarket_preordersystem.Application.Users.RegisterProducer
{
    /// <summary>
    /// Árus regisztrációja. A létrejövő Producer.Status alapból Pending — a piacvezető
    /// jóváhagyása (Producer.Approve(), külön use case) nélkül nem hozhat létre terméket
    /// (ld. Product.Create invariáns). Ez a use case tehát NEM ad azonnali listázási jogot.
    /// </summary>
    public sealed class RegisterProducerHandler
    {
        private readonly IUserRepository _userRepository;
        private readonly IProducerRepository _producerRepository;
        private readonly IMarketRepository _marketRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditLogRepository _audit;
        private readonly ICurrentUserService _currentUser;

        public RegisterProducerHandler(
            IUserRepository userRepository,
            IProducerRepository producerRepository,
            IMarketRepository marketRepository,
            IPasswordHasher passwordHasher,
            IUnitOfWork unitOfWork,
            IAuditLogRepository audit,
            ICurrentUserService currentUser)
        {
            _audit = audit;
            _currentUser = currentUser;
            _userRepository = userRepository;
            _producerRepository = producerRepository;
            _marketRepository = marketRepository;
            _passwordHasher = passwordHasher;
            _unitOfWork = unitOfWork;
        }

        public async Task<int> HandleAsync(RegisterProducerCommand command, CancellationToken cancellationToken = default)
        {
            RegisterProducerValidator.Validate(command);

            if (await _userRepository.EmailExistsAsync(command.Email, cancellationToken))
                throw new ConflictException("Ez az e-mail cím már regisztrálva van.");

            var market = await _marketRepository.GetByIdAsync(command.MarketId, cancellationToken)
                ?? throw new NotFoundException($"Nem található piac ezzel az azonosítóval: {command.MarketId}.");

            var passwordHash = _passwordHasher.Hash(command.Password);
            var user = User.Register(
                command.FirstName,
                command.LastName,
                command.Email,
                passwordHash,
                Role.Producer,
                command.PhoneNumber);

            // A standot a piacvezető osztja ki. Megadni csak akkor lehet, ha a stand létezik és szabad.
            if (command.StallNumber > 0)
            {
                if (!market.Layout.HasStall(command.StallNumber))
                    throw new ConflictException($"A(z) {command.StallNumber}. stand nem szerepel a piac elrendezésében; hagyd üresen, a piacvezető kiosztja.");
                var taken = (await _producerRepository.ListAsync(null, market.Id, cancellationToken))
                    .Any(p => p.StallNumber == command.StallNumber && p.Status != ProducerStatus.Rejected);
                if (taken)
                    throw new ConflictException($"A(z) {command.StallNumber}. stand már foglalt; hagyd üresen, a piacvezető kiosztja.");
            }
            var producer = Producer.Register(market, command.ProducerName, command.StallNumber);
            user.AttachProducerProfile(producer);

            await _userRepository.AddAsync(user, cancellationToken);
            await _producerRepository.AddAsync(producer, cancellationToken);

            // két bejegyzés: a fiók és az árus-profil; a végrehajtó maga az új felhasználó
            await _audit.RecordCreatedAsync(_currentUser, "UserRegistered", "User", () => user.Id,
                new { user.LastName, user.FirstName, user.Email, user.PhoneNumber, user.Role }, actorId: () => user.Id, cancellationToken: cancellationToken);
            await _audit.RecordCreatedAsync(_currentUser, "ProducerRegistered", "Producer", () => producer.Id,
                new { producer.Name, Market = market.Name, producer.StallNumber, producer.Status }, actorId: () => user.Id, cancellationToken: cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return user.Id;
        }
    }
}
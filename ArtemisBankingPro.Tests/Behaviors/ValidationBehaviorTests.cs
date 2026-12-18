using ArtemisBankingPro.Application.Behaviors;
using ArtemisBankingPro.Application.Features.Users.Commands.UpdateUser;
using FluentValidation;
using MediatR;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ArtemisBankingPro.Tests.Behaviors
{
    public class ValidationBehaviorTests
    {
        [Fact]
        public async Task InvalidRequest_ThrowsValidationExceptionWithReadableMessage_AndDoesNotCallHandler()
        {
            // UpdateUserCommand es un IRequest sin respuesta: antes el behavior no lo cubría.
            var behavior = new ValidationBehavior<UpdateUserCommand, Unit>(new[] { new UpdateUserCommandValidator() });
            var handlerCalled = false;

            var ex = await Assert.ThrowsAsync<ValidationException>(() =>
                behavior.Handle(new UpdateUserCommand { Id = 1 }, _ => { handlerCalled = true; return Task.FromResult(Unit.Value); }, CancellationToken.None));

            Assert.False(handlerCalled);
            Assert.Contains("El nombre es requerido.", ex.Message);
            Assert.DoesNotContain("Validation failed", ex.Message);
            Assert.NotEmpty(ex.Errors);
        }

        [Fact]
        public async Task ValidRequest_CallsHandler()
        {
            var behavior = new ValidationBehavior<UpdateUserCommand, Unit>(new[] { new UpdateUserCommandValidator() });
            var command = new UpdateUserCommand { Id = 1, FirstName = "Ana", LastName = "Pérez", Cedula = "00112345678", Email = "ana@test.com", Username = "ana" };
            var handlerCalled = false;

            await behavior.Handle(command, _ => { handlerCalled = true; return Task.FromResult(Unit.Value); }, CancellationToken.None);

            Assert.True(handlerCalled);
        }
    }
}

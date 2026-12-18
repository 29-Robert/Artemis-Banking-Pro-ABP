using ArtemisBankingPro.Application.Mappings;
using AutoMapper;
using Microsoft.Extensions.DependencyInjection;

namespace ArtemisBankingPro.Tests
{
    /// <summary>IMapper real con los perfiles de la capa de aplicación, configurado igual que en la app.</summary>
    public static class TestMapper
    {
        public static IMapper Create()
        {
            return new ServiceCollection()
                .AddLogging()
                .AddAutoMapper(cfg => cfg.AddMaps(typeof(GeneralProfile).Assembly))
                .BuildServiceProvider()
                .GetRequiredService<IMapper>();
        }
    }
}

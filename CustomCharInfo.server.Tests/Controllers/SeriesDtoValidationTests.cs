using CustomCharInfo.server.Models.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CustomCharInfo.server.Tests.Controllers
{
    public class SeriesDtoValidationTests
    {
        private static ModelStateDictionary Validate(object model)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddControllers();
            var provider = services.BuildServiceProvider();
            var context = new ActionContext { HttpContext = new DefaultHttpContext { RequestServices = provider } };
            provider.GetRequiredService<IObjectModelValidator>().Validate(context, validationState: null, prefix: "", model);
            return context.ModelState;
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void UpdateSeriesDto_WithoutAnIcon_IsValid(string? icon)
        {
            var state = Validate(new UpdateSeriesDto { SeriesName = "Kirby", SeriesIconUrl = icon! });

            Assert.True(state.IsValid, string.Join("; ", state.SelectMany(kv => kv.Value!.Errors.Select(e => $"{kv.Key}: {e.ErrorMessage}"))));
        }
    }
}

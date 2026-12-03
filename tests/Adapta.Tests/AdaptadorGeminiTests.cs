using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Adapta.Web.DTOs.Documentos;
using Adapta.Web.Services;
using Adapta.Web.ViewModels;
using Microsoft.Extensions.Configuration;

namespace Adapta.Tests;

public class AdaptadorGeminiTests
{
    private sealed class Servidor(string fonte) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("/models/gemini-3.1-flash-lite:generateContent", request.RequestUri!.AbsolutePath);
            Assert.Equal("teste", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            var pedido = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            Assert.Contains("base", pedido.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!, StringComparison.OrdinalIgnoreCase);
            var entrada = JsonDocument.Parse(pedido.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
            Assert.Equal("Um comando por linha", entrada.RootElement.GetProperty("contexto").GetProperty("necessidades").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = JsonSerializer.Serialize(new {
                    texto = "Compare. Justifique.", motivo = "As duas entregas foram separadas.", fonte }) } } } } } }) };
        }
    }

    [Theory]
    [InlineData("TEA", "F09")]
    [InlineData("TDAH", "F18")]
    [InlineData("Dislexia", "F17")]
    [InlineData("Dislexia", "F99")]
    public async Task UsaPerfilPreservaAlternativasEValidaFonte(string perfil, string fonte)
    {
        using var http = new HttpClient(new Servidor(fonte)) { BaseAddress = new Uri("http://localhost") };
        var ia = new AdaptadorGemini(http, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Gemini:ApiKey"] = "teste" }).Build());
        var form = new NovaAdaptacaoViewModel { Perfil = perfil, Necessidades = "Um comando por linha" };
        var original = new ExtractedAlternative("A", "Manter");
        var questao = new ExtractedQuestion { Enunciado = "Compare e justifique.", Alternativas = [original] };
        var prova = new ExtractedAssessment { Questoes = [questao] };
        if (fonte == "F99")
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => ia.AdaptarAsync(prova, form, default));
            Assert.Equal("Compare e justifique.", questao.Enunciado);
            return;
        }
        var parecer = Assert.Single(await ia.AdaptarAsync(prova, form, default));
        Assert.StartsWith(fonte, parecer.Referencia);
        Assert.StartsWith("https://", parecer.Url);
        Assert.Equal("Compare. Justifique.", questao.Enunciado);
        Assert.Equal(original, Assert.Single(questao.Alternativas));
    }
}

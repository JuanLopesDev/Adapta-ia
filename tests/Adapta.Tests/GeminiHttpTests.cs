using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Adapta.Web.DTOs.Documentos;
using Adapta.Web.Models;
using Adapta.Web.Services.Documentos;
using Microsoft.EntityFrameworkCore;
using static Adapta.Tests.PortalFixture;

namespace Adapta.Tests;

public sealed class GeminiHttpTests(PortalFixture portal, Xunit.Abstractions.ITestOutputHelper saida) : IClassFixture<PortalFixture>
{
    private sealed class GeminiLocalTheoryAttribute : TheoryAttribute
    {
        public GeminiLocalTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("ADAPTA_TESTAR_GEMINI") != "1")
                Skip = "Requer chave Gemini configurada e ADAPTA_TESTAR_GEMINI=1.";
        }
    }

    [GeminiLocalTheory]
    [InlineData("TEA", true)]
    [InlineData("Dislexia", true)]
    [InlineData("TDAH", false)]
    [InlineData("Dislexia", false)]
    public async Task AdaptaComModeloRealEExportaDepoisDaAprovacao(string perfil, bool quantitativa)
    {
        using var professor = await portal.LoginAsync("100", timeout: TimeSpan.FromMinutes(11));
        var arquivo = Amostras.Pdf(quantitativa ? "1. Considerando que Lia tem 6 livros e Caio tem 8 livros, calcule o total e explique como fez o calculo."
            : "1. A partir do texto de apoio, compare as opinioes dos autores e justifique sua resposta citando um trecho de cada autor.");
        using var envio = await DocumentoHttpTests.Upload(professor, "Comparacao.pdf", arquivo);
        var tela = envio.Headers.Location!.OriginalString;
        var id = Guid.Parse(tela.Split('/')[^1]);
        await using var db = portal.Contexto();
        var doc = await db.Documentos.AsNoTracking().SingleAsync(d => d.Id == id);
        var q = RevisaoDocumento.Ler(doc).Questoes.Single();
        var revisao = new EdicaoDocumento([], [new(q.Id, "1", q.Enunciado, q.Alternativas)]);
        await PostAsync(professor, tela, "/Documentos/Salvar/" + id, new() {
            ["versao"] = Convert.ToBase64String(doc.Versao), ["confirmar"] = "true", ["edicao"] = JsonSerializer.Serialize(revisao) });
        var pedido = Guid.NewGuid();
        var campos = new Dictionary<string, string> {
            ["DocumentoId"] = id.ToString(), ["SolicitacaoId"] = pedido.ToString(), ["Perfil"] = perfil,
            ["ComandosDiretos"] = "true", ["Necessidades"] = "Apresentar um comando por linha." };
        if (perfil == "TEA") campos["NivelSuporte"] = "2";
        var gerar = await PostAsync(professor, "/Painel/NovaAdaptacao", "/Painel/Gerar", campos);
        if (gerar.StatusCode != HttpStatusCode.Redirect)
        {
            var html = WebUtility.HtmlDecode(await gerar.Content.ReadAsStringAsync());
            var falha = System.Text.RegularExpressions.Regex.Match(html, @"role=""alert""[^>]*><ul><li>([^<]+)");
            Assert.Fail($"A geração retornou {gerar.StatusCode}. {falha.Groups[1].Value}");
        }
        var pagina = await professor.GetStringAsync(gerar.Headers.Location!);
        Assert.Contains("Modelo gerador", pagina);
        var linha = await db.Adaptacoes.SingleAsync(a => a.Id == pedido);
        Assert.StartsWith("Gemini/", linha.ModeloIa);
        var folha = JsonSerializer.Deserialize<Adapta.Web.ViewModels.FolhaAdaptada>(linha.Resultado!, RevisaoDocumento.Json)!;
        var textoAdaptado = folha.Conteudo.Questoes.Single().Enunciado;
        if (quantitativa) Assert.Equal(string.Join(" ", q.Enunciado.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
            string.Join(" ", textoAdaptado.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        Assert.DoesNotContain("14", textoAdaptado);
        var parecer = Assert.Single(folha.Pareceres);
        saida.WriteLine($"Questão fictícia ({perfil}): {folha.Conteudo.Questoes.Single().Enunciado}");
        saida.WriteLine($"Justificativa: {parecer.Motivo} [{parecer.Referencia}]");
        Assert.Equal(EstadoAdaptacao.EmRevisao, linha.Estado);
        Assert.Equal(arquivo, await professor.GetByteArrayAsync("/Documentos/Original/" + id));
        await PostAsync(professor, "/Painel/NovaAdaptacao", "/Painel/Aprovar/" + pedido, new());
        var pdf = await professor.GetAsync("/Painel/BaixarPdf/" + pedido);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
    }

}

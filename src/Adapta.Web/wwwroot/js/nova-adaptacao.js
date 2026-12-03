document.getElementById("imprimir-folha")?.addEventListener("click", () => window.print());

const geracao = document.getElementById("geracao");
if (geracao) {
    const enviar = geracao.querySelector("button");
    const andamento = document.getElementById("andamento-geracao");
    geracao.addEventListener("submit", () => {
        enviar.disabled = true;
        andamento.hidden = false;
    });
    window.addEventListener("pageshow", () => {
        enviar.disabled = false;
        andamento.hidden = true;
    });
}

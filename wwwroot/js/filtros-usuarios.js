const botaoFiltros = document.getElementById("abrir-filtros");

const caixaFiltros = document.getElementById("caixa-filtros");

const botaoFechar = document.getElementById("fechar-filtros");

// Abre ou fecha a caixa de filtros.
botaoFiltros.addEventListener("click", function () {

    caixaFiltros.classList.toggle("aberto");

});

// Fecha a caixa de filtros.
botaoFechar.addEventListener("click", function () {

    caixaFiltros.classList.remove("aberto");

});
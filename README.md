# Adapta

Plataforma web para professores revisarem e adaptarem a apresentação de avaliações escolares em PDF ou DOCX.

O MVP apoia avaliações destinadas a estudantes com **Autismo (TEA)**, **Dislexia** e **TDAH**. O professor envia a prova, confere a extração, escolhe os apoios, compara o resultado e aprova a versão antes de baixar o PDF.

> A geração usa a API Google Gemini, chamada pelo servidor ASP.NET. O professor também pode escolher apenas os ajustes locais de apresentação.

## Funcionalidades

- Login de professores com matrícula e senha
- Bloqueio temporário após tentativas excessivas de login
- Recuperação de senha por e-mail
- Gestão de usuários pela conta administrativa
- Upload privado de avaliações PDF e DOCX
- Validação de tipo, tamanho e integridade dos arquivos
- Extração de questões, alternativas, instruções e textos de apoio
- Revisão manual da extração antes da adaptação
- Perfil de adaptação para TEA, Dislexia e TDAH
- Apoios de apresentação escolhidos pelo professor
  - leitura ampliada e espaçamento
  - comandos mais diretos
  - marcadores nas instruções
  - espaço para resposta
- Comparativo visual entre conteúdo original e versão adaptada
- Justificativa dos apoios aplicados
- Aprovação docente e download da folha adaptada em PDF

## Tecnologias

- C# e .NET 10
- ASP.NET Core MVC
- Entity Framework Core 10
- SQL Server / LocalDB
- ASP.NET Core Identity
- Bootstrap 5, HTML, CSS e JavaScript
- PdfPig para leitura de PDF
- Open XML SDK para leitura de DOCX
- QuestPDF para geração de PDF
- xUnit para testes

## Como funciona

```text
Professor → envia PDF ou DOCX → revisa conteúdo extraído
          → informa necessidades e apoios → IA propõe ajustes → compara a adaptação
          → aprova → baixa o PDF adaptado
```

Os documentos originais são guardados fora de `wwwroot`, em diretório privado. Cada professor acessa apenas suas próprias avaliações e adaptações.

## Executar localmente

### Pré-requisitos

- SDK .NET 10
- SQL Server Express LocalDB
- PowerShell

### Instalação

Na pasta que contém `Adapta.sln`, execute:

```powershell
dotnet restore Adapta.sln
dotnet tool restore
dotnet build Adapta.sln
dotnet ef database update --project src/Adapta.Web
```

### Criar o administrador inicial

A conta inicial usa a matrícula `4805`. Defina a senha por variável de ambiente ou User Secrets.

```powershell
$senhaAdministrador = Read-Host "Senha inicial do administrador" -AsSecureString
try {
    $env:Seed__SenhaAdministrador = [PSCredential]::new("4805", $senhaAdministrador).GetNetworkCredential().Password
    dotnet run --project src/Adapta.Web --no-launch-profile -- --seed-admin
} finally {
    Remove-Item Env:Seed__SenhaAdministrador -ErrorAction SilentlyContinue
    $senhaAdministrador.Dispose()
}
```

A senha precisa ter pelo menos seis caracteres, uma letra maiúscula e uma minúscula.

### Iniciar a aplicação

```powershell
dotnet run --project src/Adapta.Web --launch-profile http
```

Acesse [http://localhost:5236/Conta/Entrar](http://localhost:5236/Conta/Entrar).

## Configurações importantes

| Variável | Finalidade |
| --- | --- |
| `ConnectionStrings__Adapta` | Conexão com o SQL Server |
| `Seed__SenhaAdministrador` | Senha usada na criação inicial do administrador |
| `Documentos__Diretorio` | Diretório privado para os arquivos originais |
| `App__UrlPublica` | URL usada na recuperação de senha |
| `Smtp__Host`, `Smtp__Porta`, `Smtp__Remetente` | Configuração de envio de e-mails |
| `Smtp__Usuario`, `Smtp__Senha` | Credenciais SMTP quando necessárias |

No ambiente de desenvolvimento, sem um host SMTP configurado, os e-mails de recuperação são gravados em `%LOCALAPPDATA%\Adapta\Emails`.

## Configurar a inteligência artificial no laboratório

Crie uma chave no [Google AI Studio](https://aistudio.google.com/apikey). No Visual Studio, clique com o botão direito em **Adapta.Web → Gerenciar Segredos do Usuário** e acrescente a propriedade ao JSON, preservando as demais:

```json
{
  "Gemini:ApiKey": "SUA_CHAVE"
}
```

Em hospedagem, configure o segredo `GEMINI_API_KEY` no servidor. O modelo padrão é `gemini-3.1-flash-lite`; para trocar, configure `Gemini__Modelo`. A geração requer internet e cota disponível no projeto Google. Para executar o Adapta localmente, instale também o .NET e configure o banco conforme os passos acima. Com a aplicação hospedada, professores acessam pelo navegador.

Em **Nova adaptação**, confirme a extração, selecione TEA, Dislexia ou TDAH e descreva as barreiras observadas, sem identificar o estudante. Com a IA marcada, a aplicação consulta módulos Markdown da base por perfil e orientações do DUA. Envia à API Gemini cada enunciado e instrução com contexto textual e recebe texto, justificativa e código de referência. O sistema resolve a citação no catálogo do projeto. Alternativas, materiais de apoio e vínculos visuais permanecem na folha. Ajustes de tipografia e espaçamento são feitos pelo renderizador.

O professor pode autorizar um ajuste de complexidade para uma questão textual pelo número revisado. Em itens com algarismos, o modelo indica pontos de quebra de linha entre trechos literais. O sistema monta o enunciado com as palavras e os valores originais, inclusive quando há autorização. Esse cuidado evita que a reformulação de um problema acrescente o resultado do cálculo. Confira gabarito, equivalência pedagógica e referências no comparativo antes da aprovação. O modelo pode errar e não interpreta imagens. Falha do modelo interrompe a geração sem salvar uma versão parcial. A versão de apresentação por regras continua disponível ao desmarcar a opção de IA.

## Limitações atuais

- PDFs escaneados não possuem OCR
- Fórmulas, gráficos, tabelas complexas e colunas podem exigir revisão manual
- Elementos visuais de PDF são sinalizados por página
- A associação automática entre uma imagem e uma questão ainda depende da conferência do professor
- O perfil de aluno existe no modelo de dados, mas não possui tela de gerenciamento

## Testes

```powershell
dotnet test tests/Adapta.Tests
```

Para incluir o teste com geração real, configure a chave do Gemini e execute:

```powershell
$env:ADAPTA_TESTAR_GEMINI = '1'
dotnet test tests/Adapta.Tests
```

O teste usa uma questão fictícia, um banco LocalDB temporário e o fluxo de upload, geração, aprovação e exportação para os três perfis.

## Estrutura da solução

```text
src/Adapta.Web/       Aplicação ASP.NET Core MVC
tests/Adapta.Tests/   Testes xUnit
KnowledgeBase/        Base pedagógica consultada na geração
tools/                 Utilitários do projeto
```

## Próximos passos

- Avaliar a equivalência das adaptações com professores
- Adicionar OCR para documentos escaneados
- Melhorar a interpretação de fórmulas, imagens e tabelas complexas

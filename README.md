# Talão — rifas online com Pix

[![CI](https://github.com/fabio-mariano-dev/talao-rifa-online/actions/workflows/ci.yml/badge.svg)](https://github.com/fabio-mariano-dev/talao-rifa-online/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Blazor Server](https://img.shields.io/badge/Blazor-Server-512BD4)
![SQLite](https://img.shields.io/badge/SQLite-EF%20Core-003B57)

Sistema web para organizar rifas beneficentes. O participante escolhe os números numa cartela que se atualiza em tempo real, reserva com nome e celular e recebe na hora um **QR Code Pix com o valor exato**. O organizador acompanha quanto já recebeu, confirma pagamentos, cobra pendências pelo WhatsApp e registra o número sorteado.

O projeto começou como uma ferramenta para uma rifa beneficente real, controlada até então por mensagens e anotações. Os pontos que mais importavam eram três: garantir que um número nunca fosse vendido para duas pessoas, saber exatamente quem já tinha pago e evitar erros na hora de fazer o Pix.

## Demonstração

[![Vídeo de demonstração: reserva, pagamento com Pix, confirmação pelo organizador e sorteio](docs/video/talao-demo-capa.png)](https://github.com/fabio-mariano-dev/talao-rifa-online/blob/main/docs/video/talao-demo.mp4)

Da escolha dos números ao sorteio: reserva, pagamento com Pix, confirmação pelo organizador (o comprovante do participante se atualiza sozinho) e registro do número sorteado.

![Página pública da rifa com números selecionados](docs/screenshots/raffle-desktop.png)

## Funcionalidades

**Para quem participa**
- Cartela de números com situação ao vivo (disponível, reservado, pago); se outra pessoa reservar um número que está na sua seleção, ele sai da seleção com um aviso.
- Reserva com nome e celular, sem cadastro. Opção "Escolher para mim" para um número aleatório.
- Comprovante da reserva com **QR Code Pix e Pix Copia e Cola** gerados com o valor exato e o código da reserva como identificador da transação.
- O comprovante muda para "Pagamento confirmado" sozinho quando o organizador confirma.
- Consulta de reservas pelo número de celular.

**Para quem organiza**
- Cadastro de várias rifas: prêmio, foto, data do sorteio, quantidade de números, valor e dados do Pix (CPF, CNPJ, celular, e-mail ou chave aleatória, com validação).
- Ciclo de vida: rascunho → aberta → encerrada → sorteada (com opção de desfazer o resultado).
- Painel com valor recebido, valor pendente e percentual vendido.
- Lista de reservas com busca por nome, celular, número ou código; confirmação de pagamento em um clique.
- Detalhes da reserva: desfazer pagamento, liberar números individualmente, corrigir dados, cancelar e **mensagem pronta no WhatsApp** para cobrar ou confirmar.
- Mapa de números: toque num número vendido para abrir a reserva correspondente.
- Registro do número sorteado com prévia de quem é o dono antes de confirmar.
- Exportação das reservas em CSV (abre direto no Excel em português).

| Organizador | Detalhes da reserva |
| --- | --- |
| ![Painel da rifa](docs/screenshots/admin-raffle.png) | ![Gaveta com detalhes da reserva](docs/screenshots/admin-drawer.png) |

| Comprovante com Pix | Celular: cartela | Celular: reserva | Celular: pagamento |
| --- | --- | --- | --- |
| ![Comprovante](docs/screenshots/receipt-desktop.png) | ![Cartela no celular](docs/screenshots/board-mobile.png) | ![Reserva no celular](docs/screenshots/checkout-mobile.png) | ![Pix no celular](docs/screenshots/receipt-mobile.png) |

## Tecnologias

- **C# / .NET 10 (LTS)** e **ASP.NET Core**
- **Blazor Server** (componentes interativos com renderização no servidor e atualização via SignalR)
- **Entity Framework Core 10** com **SQLite** e migrations
- **QRCoder** para gerar o QR Code em SVG
- **xUnit** e **WebApplicationFactory** para testes de unidade, de serviço e de integração HTTP
- **GitHub Actions** para build e testes a cada push
- CSS próprio, sem framework de componentes

## Arquitetura

```
Talao.slnx
├── src/
│   ├── Talao.Core/            regras de negócio, sem dependência de UI
│   │   ├── Domain/            Raffle, Ticket, Reservation, PixSettings
│   │   ├── Services/          RaffleService, ReservationService, RaffleEvents
│   │   ├── Pix/               validação de chaves, payload BR Code, QR Code
│   │   ├── Common/            Result, CPF/CNPJ, telefone, textos
│   │   └── Data/              DbContext e migrations (SQLite)
│   └── Talao.Web/             Blazor Server
│       ├── Components/Pages/  Public/ (participante) e Admin/ (organizador)
│       ├── Components/Shared/ cartela, pagamento Pix, diálogos
│       ├── Endpoints/         login, logout, imagem do prêmio, CSV
│       └── Infrastructure/    configuração, formatação pt-BR, dados de demonstração
└── tests/
    └── Talao.Tests/           unidade, serviços (SQLite real) e integração HTTP
```

São dois projetos de aplicação: **Core** concentra domínio, regras e persistência; **Web** só apresenta e orquestra. Para o tamanho do sistema, separar mais (repositórios genéricos, CQRS, camadas de Application/Infrastructure) aumentaria a quantidade de código sem trazer benefício real. Os serviços usam `IDbContextFactory` diretamente, o que combina com o ciclo de vida longo dos componentes do Blazor Server.

### Decisões técnicas

**Nenhum número é vendido duas vezes.** Cada número é uma linha na tabela `Tickets`. A reserva acontece dentro de uma transação de escrita e marca os números com um único `UPDATE ... WHERE ReservationId IS NULL`. Se a quantidade de linhas afetadas for menor que a de números pedidos, alguém chegou antes: a transação é desfeita, nada é reservado e a tela informa quais números foram perdidos. Um teste dispara oito reservas simultâneas do mesmo número e verifica que só uma é aceita.

**Pix gerado, não digitado.** O sistema monta o payload "Copia e Cola" no padrão EMV do Banco Central (campos TLV e CRC16-CCITT) com o valor da reserva e o código dela como identificador. O teste reproduz o exemplo oficial do manual do BCB. Chaves são validadas por tipo, incluindo dígitos verificadores de CPF e CNPJ.

**Valor congelado na reserva.** Cada reserva guarda o preço unitário do momento em que foi feita. Mudar o valor da rifa depois não altera o que já foi combinado com os participantes.

**Histórico preservado.** Reservas canceladas não são apagadas; os números voltam a ficar livres e o registro continua disponível no filtro "Canceladas". Reservas pagas só podem ser canceladas depois de desfazer o pagamento, em duas etapas explícitas.

**Tempo real sem infraestrutura extra.** Toda alteração publica um evento em memória (`RaffleEvents`) e as telas abertas daquela rifa se recarregam. O Blazor Server já mantém a conexão com cada navegador, então não há polling nem servidor de mensagens. A contrapartida é exigir uma única instância da aplicação, o que é adequado ao porte do sistema.

**SQLite.** Quem clona o repositório roda o projeto sem instalar banco de dados. O modo WAL permite leituras enquanto uma reserva está sendo gravada. Trocar para SQL Server ou PostgreSQL exige apenas mudar o provider do EF Core e gerar novas migrations.

**Segurança.** Há um único administrador, com credenciais fora do código (user secrets ou variáveis de ambiente) e a aplicação não inicia sem uma senha de pelo menos 10 caracteres. O login é um endpoint com proteção antiforgery, comparação em tempo constante e limite de 5 tentativas por minuto por IP. O cookie é `HttpOnly` e `SameSite=Strict`. A página pública mostra apenas o primeiro nome dos participantes. Fotos enviadas são validadas pelo tamanho e pela assinatura do arquivo, não só pela extensão. O CSV exportado neutraliza fórmulas (proteção contra CSV injection).

## Como executar

Pré-requisito: [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
git clone https://github.com/fabio-mariano-dev/talao-rifa-online.git
cd talao-rifa-online
dotnet run --project src/Talao.Web --launch-profile http
```

Acesse **http://localhost:5180**. Na primeira execução o banco é criado em `src/Talao.Web/App_Data/talao.db` e, em ambiente de desenvolvimento, preenchido com uma rifa de demonstração com reservas fictícias.

Área do organizador: **http://localhost:5180/admin**. Em desenvolvimento o usuário é `admin` e a senha está em `src/Talao.Web/appsettings.Development.json` (uso exclusivamente local).

Para recomeçar do zero, apague a pasta `src/Talao.Web/App_Data`.

### Testes

```bash
dotnet test
```

São 77 testes: regras de Pix, CPF/CNPJ e telefone; serviços de rifa e reserva contra um SQLite real (incluindo concorrência); e testes de integração que sobem a aplicação inteira e verificam páginas públicas, proteção do painel, login com antiforgery, cabeçalhos de segurança e exportação CSV.

## Configuração em produção

Defina as variáveis de ambiente (o padrão `__` substitui `:`):

| Variável | Descrição |
| --- | --- |
| `Admin__Username` | Usuário do organizador (padrão `admin`) |
| `Admin__Password` | Senha do organizador, mínimo de 10 caracteres. Obrigatória. |
| `ConnectionStrings__Talao` | Caminho do banco, ex.: `Data Source=/var/data/talao.db` |
| `ASPNETCORE_ENVIRONMENT` | `Production` (padrão ao publicar) |

```bash
dotnet publish src/Talao.Web -c Release -o publish
```

Ao hospedar, use HTTPS, habilite WebSockets e mantenha uma única instância (as atualizações em tempo real são distribuídas em memória). Os dados de demonstração ficam desligados fora do ambiente de desenvolvimento.

## Limitações conhecidas

- A confirmação de pagamento é manual: o organizador confere o extrato e confirma. Integrar com a API de um banco ou PSP permitiria confirmar automaticamente pelo identificador da transação, que já é enviado no Pix.
- Reservas não expiram sozinhas; o organizador cancela as que não forem pagas.
- Um único administrador por instalação.

## Licença

[MIT](LICENSE)

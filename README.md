# Perto — Seu dia, mais simples

**English overview:** Full-stack MVP for shared plans, lists and expenses, with a WhatsApp integration pilot. Development is paused; the product is not publicly available.

MVP de um produto para organizar **planos compartilhados, listas e despesas**. Backend ASP.NET Core (.NET 10), PostgreSQL, React/TypeScript e Docker.

> **Status em 30/11/2026: desenvolvimento pausado.** O Perto é um MVP/protótipo, **não está liberado para uso público ou produção comercial**. A implementação foi preservada neste repositório para possível retomada. A integração de WhatsApp está tecnicamente funcional no servidor, mas a Meta bloqueia a **entrega das respostas** ao destinatário brasileiro (erro de entrega `130497`). Não há previsão confirmada de liberação.

## Estado do projeto

| Componente | Situação |
|---|---|
| API principal ASP.NET Core, frontend React e funcionalidades de planos/despesas | Código de MVP disponível no repositório; não confundir com uma implantação pública validada |
| Piloto do WhatsApp em .NET 10 | Implantado no Railway e testado em 30/11/2026 |
| Webhook da Meta | Verificação e recebimento de mensagens reais confirmados |
| Resposta do piloto para a WhatsApp Cloud API | Requisições de envio aceitas com HTTP 200 após correção do token |
| Entrega das respostas ao WhatsApp | **Falha na Meta com `failed / 130497`**, apesar do HTTP 200 no envio |
| Disponibilidade pública do bot | **Não disponível**; o piloto limita os remetentes autorizados e mantém as listas apenas em memória |

**Diagnóstico:** a Meta aceita as respostas, mas retorna posteriormente uma falha de entrega por restrição de mensagens ao país do destinatário. A ausência de localização principal no portfólio empresarial foi observada, porém **não há comprovação de que seja a causa do bloqueio**. A pendência financeira indicada no painel foi paga e o painel de suporte não mostrava problemas, mas a falha `130497` persistiu no último teste. O número usado no piloto é o número americano de **teste** da Meta; um número brasileiro próprio não chegou a ser registrado.

O webhook da **API principal** (`/api/whatsapp/webhook`) é separado do webhook do **piloto** (`/webhook`). A API principal contém a estrutura de recebimento/verificação; o fluxo de resposta com comandos `menu`, `dividir` e `lista` está implementado no piloto.

**O desenvolvimento foi interrompido por decisão de escopo neste momento; não há alterações pendentes de código nesta atualização de documentação.**

## Funcionalidades entregues

- Cadastro/login com hash BCrypt e autenticação JWT
- Criação de planos e compartilhamento de convite
- Participação por código; acesso aos dados limitado a integrantes
- Lista de itens com marcação de concluído
- Registro de despesas com pagador e divisão igual entre integrantes, incluindo centavos
- Interface web responsiva com acesso por celular
- Endpoint de saúde e webhook da Meta com verificação de assinatura SHA-256
- Docker Compose + testes unitários de divisão e pipeline de build no GitHub Actions

## Requisitos

- Docker + Docker Compose **ou** .NET SDK 10, Node.js 22 e PostgreSQL 17.

## Executar com Docker

```bash
cp .env.example .env
# Altere POSTGRES_PASSWORD e JWT_SECRET com valores fortes e aleatórios.
docker compose up --build -d
```

Abra http://localhost:3000. A API estará em http://localhost:8080/health.

**Aviso:** Docker Compose é para ambiente local. Antes de hospedar, configure HTTPS, armazenamento seguro de segredos, monitoramento, backup, migrations, proteção contra abuso (rate limiting em login) e políticas de privacidade. `EnsureCreated` foi usado para facilitar o primeiro boot e deverá ser substituído por migrações EF Core.

## Executar sem Docker

1. Inicie um PostgreSQL local e crie o banco `perto`.
2. Configure as variáveis `ConnectionStrings__Default`, `Jwt__Secret`, `Frontend__Origin`.
3. Rode `dotnet run --project backend/Perto.Api` e `npm install && npm run dev` na pasta `frontend`.

## Principais rotas

| Método | Rota | Uso |
|---|---|---|
| POST | `/api/auth/register` | Cadastrar |
| POST | `/api/auth/login` | Autenticar |
| GET | `/api/me` | Perfil |
| GET / POST | `/api/plans` | Listar/criar planos |
| POST | `/api/plans/join/{inviteCode}` | Aceitar convite |
| GET | `/api/plans/{id}` | Detalhes para integrantes |
| POST | `/api/plans/{id}/items` | Adicionar item |
| PATCH | `/api/plans/{id}/items/{itemId}` | Concluir item |
| DELETE | `/api/plans/{id}/items/{itemId}` | Excluir item |
| POST | `/api/plans/{id}/expenses` | Registrar despesa |
| DELETE | `/api/plans/{id}/expenses/{expenseId}` | Proprietário remove despesa |
| GET / POST | `/api/whatsapp/webhook` | Verificação Meta/evento assinado |

Endpoints de planos exigem `Authorization: Bearer <token>`.

## Próximas fases

1. Migrações, testes de integração, rate limiting, e-mail verificado e recuperação de conta.
2. Integrar Cloud API com consentimento, filas e idempotência; páginas com links de compartilhamento.
3. Comparação de preços apenas com dados permitidos, identificando fontes e atualização.
4. Pesquisa de lugares com provedor autorizado; cálculo de rotas e orçamento.
5. Métricas de retenção, LGPD, pagamentos e monetização.

## Segurança

Não envie segredos para o repositório. Dados e convites são privados a usuários autenticados; convites funcionam como credenciais de acesso e não devem ser publicados. O JWT é armazenado em `localStorage` neste protótipo; antes de produção prefira sessão com cookie HttpOnly/SameSite/CSRF. Valores de divisão são calculados em centavos.

## Licença

Licença ainda não definida; mantenha o repositório privado até decidir os termos de distribuição.

## Piloto do WhatsApp (sem banco)

Consulte [o guia do piloto](backend/Perto.WhatsAppPilot/README.md) para entender a integração oficial com o WhatsApp. Esse projeto .NET 10 funciona separadamente da API principal e não depende de PostgreSQL nem de Docker local. **O piloto recebe mensagens, mas as respostas não foram entregues ao usuário final nos últimos testes em 30/11/2026, devido à restrição `130497` da Meta.** Não considere as instruções de teste como prova de disponibilidade atual.

### Se o desenvolvimento for retomado

1. Confirmar com a Meta a elegibilidade da conta e a remoção da restrição de entrega por país; não assumir que alterar o endereço ou pagar uma pendência resolva `130497`.
2. Se autorizado e necessário, cadastrar um número comercial brasileiro próprio, atualizar `Meta__PhoneNumberId` e `Meta__AccessToken` no Railway e conferir a inscrição da nova WABA no evento `messages`.
3. Enviar um comando real e verificar **status de entrega `delivered`** no webhook, além da resposta recebida no celular; HTTP 200 na requisição à Meta, isoladamente, **não comprova entrega**.
4. Antes de abrir ao público, substituir tokens temporários ou expostos, implementar persistência de dados, controles de acesso e abuso, consentimento, monitoramento e requisitos da plataforma.

**Segurança:** revogar qualquer token compartilhado anteriormente em conversas ou capturas de tela; nunca versionar credenciais no GitHub.

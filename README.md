# Perto — Seu dia, mais simples

MVP de um produto para organizar **planos compartilhados, listas e despesas**. Backend ASP.NET Core (.NET 10), PostgreSQL, React/TypeScript e Docker.

> **Estado:** versão inicial para desenvolvimento e validação. Não é um produto pronto para produção. O webhook oficial do WhatsApp está preparado para validar a assinatura, mas **não envia mensagens ainda**. Comparação de preços, rotas e pagamentos também não foram implementados.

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

Para receber e responder mensagens no número de teste da Meta, leia [o guia do piloto](backend/Perto.WhatsAppPilot/README.md). Esse projeto .NET 10 funciona separadamente da API principal e não depende de Docker ou PostgreSQL.

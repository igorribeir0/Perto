# Perto WhatsApp Pilot — sem PostgreSQL ou Docker

Este projeto ASP.NET Core .NET 10 separado da API principal recebe e responde mensagens via **WhatsApp Cloud API** oficial. Usa número de teste, permite somente os destinatários configurados, valida a assinatura HMAC e guarda listas em memória.

## 1 — Configurar a Meta

- Acesse https://developers.facebook.com/apps/ e crie um aplicativo com o caso de uso WhatsApp.
- No painel de configuração da API do WhatsApp, obtenha o **número de teste**, o **Phone Number ID** e o **token de acesso temporário**.
- Cadastre seu próprio WhatsApp como **destinatário de teste** e conclua a verificação.
- Em configurações básicas do aplicativo, consulte o **App Secret** (não compartilhe nem suba ao GitHub).

## 2 — Configurar no terminal PowerShell do VS Code

Na raiz do projeto Perto, substitua os exemplos pelos valores da Meta (sem publicar nenhum segredo):

```powershell
dotnet user-secrets set "Meta:VerifyToken" "UMA_STRING_ALEATORIA_CRIADA_POR_VOCE" --project .\backend\Perto.WhatsAppPilot
dotnet user-secrets set "Meta:AppSecret" "APP_SECRET_DA_META" --project .\backend\Perto.WhatsAppPilot
dotnet user-secrets set "Meta:AccessToken" "TOKEN_TEMPORARIO_DA_META" --project .\backend\Perto.WhatsAppPilot
dotnet user-secrets set "Meta:PhoneNumberId" "PHONE_NUMBER_ID_DA_META" --project .\backend\Perto.WhatsAppPilot
dotnet user-secrets set "Pilot:AllowedNumbers" "5511999999999" --project .\backend\Perto.WhatsAppPilot
```

Em **Pilot:AllowedNumbers**, use seu número WhatsApp com o código 55 e DDD, sem o sinal +; deve estar autorizado como destinatário de teste na Meta. Para mais números autorizados, separe por vírgula. Para definir a versão Graph API do painel, opcionalmente:

```powershell
dotnet user-secrets set "Meta:GraphVersion" "v27.0" --project .\backend\Perto.WhatsAppPilot
```

> **Atenção:** user-secrets mantém segredos fora do Git, mas não os criptografa no computador. Não envie capturas de tela com tokens.

## 3 — Iniciar

```powershell
dotnet run --project .\backend\Perto.WhatsAppPilot --urls http://localhost:5087
```

Visite http://localhost:5087/health no navegador. Deve retornar status **ok**.

## 4 — Tornar o webhook acessível por HTTPS

Caso seja autorizado no computador/rede que você está usando, configure https://ngrok.com/download e em um segundo terminal execute:

```powershell
ngrok http 5087
```

No painel da Meta (WhatsApp → Configuration / Webhooks), configure:

- **Callback URL:** `https://SEU-ENDERECO.ngrok.app/webhook`
- **Verify Token:** valor exato de `Meta:VerifyToken`
- Inscreva o campo **messages** dos eventos.

O servidor .NET e o ngrok precisam permanecer ligados. Uma URL de túnel que mudar exigirá atualizar o webhook da Meta.

> **Computador corporativo:** não abra túnel público sem autorização expressa da empresa. Caso não seja permitido, execute o piloto na sua máquina pessoal.

## 5 — Testar pelo WhatsApp

Abra a conversa com o **número de teste fornecido pela Meta** e envie:

```text
oi
dividir 120 por 4
lista adicionar café
lista adicionar arroz
lista
lista limpar
```

O Perto responde às mensagens de texto quando o telefone está permitido em `Pilot:AllowedNumbers`.

## Limites deste primeiro piloto

- Apenas usuários/números permitidos e número de teste; não atende o público geral.
- Lista de compras e IDs de mensagens ficam em memória e somem ao reiniciar.
- Não há IA, preços em tempo real, envio proativo ou processamento de conversas privadas.
- A configuração comercial/produção exige controles de segurança, persistência, filas, consentimento e regras de mensagens da Meta.

## Hospedagem online 24/7

Leia [DEPLOY-RAILWAY.md](DEPLOY-RAILWAY.md) para publicar este piloto com HTTPS público no Railway e configurar o webhook da Meta. O piloto permanece limitado aos números autorizados e não oferece armazenamento persistente.

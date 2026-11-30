# Hospedagem 24/7 do Perto WhatsApp no Railway

Este guia publica o **backend/Perto.WhatsAppPilot** (ASP.NET Core 10) com HTTPS público. O serviço roda na nuvem, independente do computador do desenvolvedor. Sem PostgreSQL e sem Docker instalado localmente.

## Antes de publicar

- **Revogue o token Meta que apareceu em prints/conversa** e crie outro. Nunca use o token vazado.
- Não envie nenhum segredo ao GitHub nem insira segredos em arquivos \`.env\` versionados.
- O número de teste do WhatsApp **só conversa com destinatários autorizados**. Hospedagem 24/7 não altera essa limitação.
- Para acesso de qualquer pessoa, será necessário conectar um **número comercial real** e seguir as exigências aplicáveis da Meta, configurar credenciais de longa duração, políticas de mensageria, custos e privacidade.
- O piloto guarda listas apenas em **memória**; reiniciar ou atualizar o serviço apaga esses dados. Não é produção completa.

## A. Deploy no Railway

1. Em https://railway.com, entre com sua conta e autorize o acesso ao repositório GitHub **igorribeir0/Perto**.
2. Crie um projeto Railway vazio e adicione um serviço do GitHub.
3. Selecione o repositório **igorribeir0/Perto**. Configure a branch **feat/whatsapp-pilot** enquanto as alterações não estiverem em main.
4. Em **Settings → Source / Root Directory**, defina **/backend/Perto.WhatsAppPilot**. Essa pasta tem o Dockerfile (usado pelo Railway para construir a imagem).
5. Em **Variables**, adicione as variáveis abaixo com os **valores verdadeiros**, diretamente no painel Railway.

| Variável Railway | Origem |
|---|---|
| \`Meta__VerifyToken\` | Gere uma frase longa e imprevisível. Deve ser igual ao token de verificação informado à Meta. |
| \`Meta__AppSecret\` | Chave secreta do aplicativo Meta → Configurações → Básico. |
| \`Meta__AccessToken\` | Token **novo** do WhatsApp; troque o temporário quando expirar. |
| \`Meta__PhoneNumberId\` | Identificador do número de teste/comercial utilizado no envio. |
| \`Meta__GraphVersion\` | Versão Graph API suportada pelo aplicativo, conforme documentação/painel, por exemplo \`v27.0\`. |
| \`Pilot__AllowedNumbers\` | Números autorizados, sem sinal +, separados por vírgula, com país e DDD. |

O ASP.NET Core mapeia **dois underscores** para a notação \`:\`, por exemplo \`Meta__VerifyToken\` → \`Meta:VerifyToken\`.

Não configure \`PORT\` manualmente: Railway fornece a variável. O Dockerfile inicia a API em \`0.0.0.0:$PORT\`.

6. Faça deploy e confirme nos logs que o serviço iniciou. Se qualquer variável estiver ausente, a API registra qual nome está faltando (não o valor).
7. Em **Settings → Networking → Public Networking**, clique em **Generate Domain**.
8. Abra \`https://SEU-DOMINIO.up.railway.app/health\`. Resultado esperado: \`{"service":"Perto WhatsApp Pilot","status":"ok"}\`.

## B. Conectar o webhook da Meta

1. No painel Meta Developers do aplicativo Perto, abra o caso de uso WhatsApp e procure **Configuration → Webhook**.
2. URL do callback: \`https://SEU-DOMINIO.up.railway.app/webhook\`
3. Verify Token: **o mesmo texto configurado em \`Meta__VerifyToken\`** no Railway.
4. Clique em **Verify and Save** (ou equivalente).
5. Assine o evento **messages** do WhatsApp.
6. Envie \`oi\` de um número habilitado como destinatário de teste para o número de teste da Meta.

Se funcionar, o Perto responderá com o menu. Experimente \`dividir 120 por 4\`, \`lista adicionar arroz\` e \`lista\`.

## C. Checagens e dificuldades comuns

- **/ retorna 404**: esperado; use **/health** para disponibilidade e **/webhook** para a Meta.
- **Webhook com 403 ao verificar**: \`Meta__VerifyToken\` e Verify Token da Meta diferentes.
- **Webhook com 401**: assinatura HMAC inválida / \`Meta__AppSecret\` errado.
- **Não responde**: confirme assinatura do evento \`messages\`, número de origem do webhook correspondente a \`Meta__PhoneNumberId\`, telefone permitido em \`Pilot__AllowedNumbers\`, validade do Access Token e logs HTTP 4xx/5xx enviados à Meta.
- **Ainda não há resposta**: a API só trata **mensagens de texto** e números permitidos.
- **Erro durante build Docker**: confirme que **Root Directory** aponta para a subpasta do piloto, não para o frontend ou para a raiz do monorepo.

## D. Para o lançamento ao público

Este piloto demonstra o fluxo ponta a ponta; não o exponha comercialmente sem estas melhorias:

1. Registrar um número próprio e configuração WABA de produção, conforme onboarding da Meta; configurar token de usuário de sistema e permissões apropriadas.
2. Remover a lista fixa de destinatários **somente depois** de implementar controles de abuso, autenticação/consentimento e política de privacidade.
3. Criar persistência PostgreSQL para listas e IDs de mensagens (deduplicação), tarefas em background e tratamento de reentregas.
4. Criar rate limiting, controles de custos e observabilidade sem registrar conteúdo de mensagens e segredos.
5. Respeitar as janelas de atendimento de 24 horas, os templates aprovados exigidos para mensagens fora da janela e as regras de cobrança da Meta.

## Referências

- Railway: https://docs.railway.com/deployments/monorepo
- Railway Dockerfiles: https://docs.railway.com/builds/dockerfiles
- Railway domínios: https://docs.railway.com/networking/public-networking
- Railway variáveis: https://docs.railway.com/variables
- Meta WhatsApp: https://developers.facebook.com/documentation/business-messaging/whatsapp/overview

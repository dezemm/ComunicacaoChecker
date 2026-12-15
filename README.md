# Comunicação Checker

<p align="center">
  <a href="https://github.com/dezemm/ComunicacaoChecker/releases/latest/download/ComunicacaoChecker.zip">
    <img src="https://img.shields.io/badge/Baixar-ComunicacaoChecker.zip-2ea44f?style=for-the-badge&logo=windows" alt="Baixar o aplicativo (.zip)">
  </a>
</p>

<p align="center">
  <b><a href="https://github.com/dezemm/ComunicacaoChecker/releases/latest/download/ComunicacaoChecker.zip">⬇ Baixar a última versão (ComunicacaoChecker.zip)</a></b><br>
  Windows 10/11 · 64 bits · não precisa instalar nem ter o .NET
</p>

O Comunicação Checker é um aplicativo para Windows, em português, que diagnostica a comunicação do **PDV** e da **Retaguarda** do Linx BIG com as integrações externas: TEF, QR Linx, iFood, SEFAZ (NFC-e e NF-e), Farmácia Popular, DOME, iMendes, Fidelidade, Convênio, TRN Centre e outras. Ele mostra **onde** a comunicação falha (DNS, porta TCP ou resposta HTTP/HTTPS) e oferece ferramentas de manutenção da rede da máquina, com ponto de restauração.

## Instalação

1. Clique no botão **Baixar** acima.
2. Extraia o `.zip` em uma pasta qualquer, como `C:\Suporte\ComunicacaoChecker` ou um pendrive.
3. Abra o **`ComunicacaoChecker.exe`**.

O app não precisa de instalação. Mantenha `ComunicacaoChecker.exe` e `integracoes.json` **na mesma pasta**.

> Na primeira execução, o Windows SmartScreen pode avisar que o app não é reconhecido. Clique em **Mais informações → Executar assim mesmo**.

## Tela inicial

| Botão | Para que serve |
|---|---|
| **PDV** | Testa as integrações do caixa. |
| **Retaguarda** | Testa as integrações da retaguarda. |
| **Limpeza de rede – Máquina** | Consulta e corrige a configuração de rede do computador. |
| **Gerar relatório da operação** | Mostra o resumo dos testes para copiar no chamado ou exportar em TXT. |
| **Atividade recente** | Retesta a última integração, mostra os resultados anteriores e conclui pendências, como o DNS após reiniciar. |

Use **Voltar** (ou `Alt + ←`) para retornar uma tela e **Home** para ir direto à tela inicial.

## O que cada teste verifica

Ao clicar em uma integração, o app executa estas etapas em sequência:

| Etapa | O que significa se falhar |
|---|---|
| **DNS** | O computador não conseguiu descobrir o endereço do servidor. Pode ser o DNS da rede ou do provedor. |
| **TCP** | O endereço foi encontrado, mas a porta está bloqueada, possivelmente por firewall, proxy ou rede da loja. |
| **HTTP/HTTPS** | A conexão abriu, mas o servidor respondeu com erro ou houve falha de certificado/TLS. |

Se a etapa HTTP/HTTPS falhar, o app **retesta automaticamente** só o DNS e o TCP do servidor e registra o reteste no histórico. Clique em uma etapa para ver a saída técnica completa.

> Os testes **não enviam vendas, notas fiscais, cadastros ou senhas**. Eles fazem apenas uma consulta simples de conectividade.

## Integrações disponíveis

**PDV**
- QR Linx, TEF, iFood, Recarga RV, Funcional Card, Licença Sistema BIG, DermaClub, SEFAZ – NFC-e por UF, Farmácia Popular, Fidelidade, Convênio, Portal da drogaria

**Retaguarda**
- DOME (Linx e Azure), iMendes (4 rotas), SEFAZ – NF-e por UF, Conciliação de cartão (Equals), Envio de SNGPC, Relatorios BIG e PlugPharma

## Limpeza de rede – Máquina

| Ferramenta | O que faz | Precisa de administrador? |
|---|---|---|
| **Ver dados da rede** | Mostra IP, gateway e DNS do adaptador. | Não |
| **Teste de ping** | Faz ping da *Internet local* (gateway, referências externas e HTTPS) ou de um *endereço manual*. | Não |
| **Tracert** | Rastreia o caminho até uma integração e indica se o problema parece estar na máquina, no gateway, na rede intermediária ou perto do destino. | Não |
| **Comparar DNS** | Resolve o mesmo nome no DNS atual, no Google (8.8.8.8) e na Cloudflare (1.1.1.1). | Não |
| **Limpar cache DNS** | Executa `ipconfig /flushdns`. | Sim |
| **Redefinir Winsock / TCP/IP** | Executa `netsh winsock reset` e `netsh int ip reset`. | Sim, e reinício |
| **DNS público** | Configura o DNS do adaptador para servidores públicos. | Sim |
| **Protocolos TLS** | Habilita TLS 1.2/1.3 no Windows (Schannel). | Sim |
| **Limpeza expressa** | Combina firewall, comparação de DNS, reset de Winsock e TCP/IP, limpeza de cache e TLS. | Sim, e reinício |
| **Restaurar** | Volta a configuração salva antes da última alteração. | Sim |

**Segurança:** antes de qualquer alteração, o app pede confirmação e **salva um ponto de restauração**, que guarda IP, gateway, DNS e TLS. Quando o Windows pede permissão de administrador, a janela de autorização aparece automaticamente. Se for preciso reiniciar, o app avisa e oferece o botão **Reiniciar Windows**.

## Relatório para o chamado

Em **Gerar relatório da operação**:
- A aba **Resumo** mostra o resultado de cada teste em linguagem simples. Use **Copiar resumo** e cole no chamado.
- A aba **Detalhes técnicos** traz a saída completa dos comandos. Use **Exportar TXT** para salvar o arquivo.

## Onde ficam os dados

O histórico e os pontos de restauração ficam na pasta **`Dados`**, ao lado do executável, porque o app funciona em modo portátil. Se essa pasta não aceitar gravação, como em um local protegido, eles vão para `%LOCALAPPDATA%\ComunicacaoChecker`. Para apagar o histórico, feche o app e exclua essa pasta.

## Ajustar os endereços (`integracoes.json`)

Se a loja usa outro servidor, por exemplo no envio de SNGPC, edite o `integracoes.json` com o Bloco de Notas, salvando em UTF-8:

```json
{ "id": "sngpc", "nome": "Envio de SNGPC", "host": "sngpc.anvisa.gov.br", "porta": 443, "url": "https://sngpc.anvisa.gov.br/webservice/sngpc.asmx" }
```

- `host` e `porta` definem o destino do teste DNS + TCP.
- `url` define a consulta HTTP/HTTPS. Use `null` para testar só a porta.
- **Nunca** coloque senhas, tokens ou credenciais no arquivo.

O app relê o arquivo a cada teste, então não precisa reabri-lo.

## Problemas comuns

| Sintoma | O que fazer |
|---|---|
| O app não abre uma segunda vez | Só uma janela por usuário é permitida. Procure a janela já aberta. |
| "Aguardando configuração" em um cartão | Preencha `host` e `porta` dessa integração no `integracoes.json`. |
| O ping falha, mas o HTTPS funciona | Muitos servidores bloqueiam ping (ICMP). Nesse caso não é problema. |
| "Autorização do Windows cancelada" | A janela de administrador foi recusada. Repita e clique em **Sim**. |


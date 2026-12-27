![Pulse Clicker — Cliques e macros no seu ritmo](docs/pulse-clicker-rounded.png)

<p align="center">
  <a href="https://github.com/Erediin/PulseClicker/releases/latest/download/Setup.exe"><img alt="Baixar instalador para Windows" src="https://img.shields.io/badge/Baixar_instalador-7844DC?style=for-the-badge&amp;logo=github&amp;logoColor=white"></a>
  <a href="https://github.com/Erediin/PulseClicker/releases/latest/download/PulseClicker.exe"><img alt="Baixar versão portátil" src="https://img.shields.io/badge/Vers%C3%A3o_port%C3%A1til-28233F?style=for-the-badge&amp;logo=github&amp;logoColor=white"></a>
</p>

**Pulse Clicker** automatiza cliques no Windows. Siga o cursor, escolha um ponto fixo ou monte uma sequência com uma pausa diferente em cada posição. Pressione **F6** para iniciar ou parar e use o **botão direito** para interromper a execução.

<p align="center">
  <img width="32%" src="docs/inicio.png" alt="Cliques a cada 500 ms no tema roxo">
  <img width="32%" src="docs/macro.png" alt="Macro com três pontos no tema Tracer">
  <img width="32%" src="docs/temas.png" alt="Sete temas e ajustes da interface">
</p>

## Downloads

| Arquivo | Quando escolher |
| --- | --- |
| [Setup.exe](https://github.com/Erediin/PulseClicker/releases/latest/download/Setup.exe) | Instala no seu perfil do Windows e cria atalhos. Abra o mesmo arquivo para reinstalar ou desinstalar. |
| [PulseClicker.exe](https://github.com/Erediin/PulseClicker/releases/latest/download/PulseClicker.exe) | Rode sem instalar. Use uma pasta em que você possa salvar suas configurações. |
| [PulseClicker-Setup.zip](https://github.com/Erediin/PulseClicker/releases/latest/download/PulseClicker-Setup.zip) | Contém apenas o instalador. Extraia antes de executar. |

Requer Windows com **.NET Framework 4.8**. O SDK só é necessário para compilar. Consulte os [hashes SHA-256](https://github.com/Erediin/PulseClicker/releases/latest/download/SHA256SUMS.txt) ou veja [todas as versões](https://github.com/Erediin/PulseClicker/releases).

## Primeiro teste

1. Abra uma tela em branco no Paint e selecione o pincel.
2. No Pulse Clicker, escolha **Esquerdo**, **Simples** e **Seguir cursor**. Defina o intervalo em 1 segundo.
3. Em **Quantidade**, escolha 5. Volte ao Paint, pressione **F6** e mova o cursor devagar sobre a tela. O aplicativo para após cinco cliques.

O atalho global pode ser alterado de **F6 a F12**. Intervalos muito curtos dependem da precisão do Windows.

## Macros com vários pontos

Em **Posição → Macro**, clique em **Adicionar ponto** e depois no destino. Repita para cada posição. Os números vermelhos mostram a ordem e somem durante a execução.

| Ponto | Pausa após o clique | Próxima ação |
| --- | ---: | --- |
| 1 | 250 ms | Avançar para o ponto 2 |
| 2 | 500 ms | Avançar para o ponto 3 |
| 3 | 900 ms | Voltar ao ponto 1 se houver outra volta |

Escolha **Até parar** ou uma quantidade de voltas completas. Dê um nome à sequência e clique em **Salvar**. Para reutilizá-la, abra **Macros salvas** e selecione o nome.

> [!TIP]
> O clique de captura e o botão direito usado para parar também chegam à janela sob o cursor. Teste em uma área segura. Se mover a janela de destino ou trocar de monitor, confira as posições antes de iniciar.

## Personalização e backup

Na engrenagem, escolha entre Roxo, Rosa e branco, Vermelho, Preto, Azul, Verde e Tracer. Ajuste a escala de 70% a 140% ou mantenha a janela em primeiro plano.

Para levar seus dados a outro computador, feche o programa e copie os arquivos abaixo para a pasta do executável. A instalação padrão fica em `%LOCALAPPDATA%\Programs\Pulse Clicker`.

- `macros.xml` guarda as macros nomeadas.
- `autoclicker-settings.txt` guarda a sequência atual e os ajustes de clique.
- `interface.txt` guarda o tema, o tamanho e as preferências da janela.

O desinstalador mantém esses dados por padrão.

## Compilar no Windows

Com o SDK .NET 10 instalado, execute na raiz do repositório:

```powershell
dotnet build AutoClicker.slnx -c Release
```

O aplicativo WPF é gerado em `bin/Release/net48/PulseClicker.exe`. O projeto WinForms incorpora esse executável em `Instalador/bin/Release/net48/Setup.exe`.

## Feedback

[Relate um problema ou sugira uma melhoria](https://github.com/Erediin/PulseClicker/issues). Inclua a versão do Windows, a versão do aplicativo e os passos para reproduzir o problema. Evite anexar arquivos com dados pessoais.

Projeto independente. O ícone e o tema Tracer fazem referência a Overwatch, da Blizzard Entertainment. O projeto não tem vínculo oficial com a Blizzard.

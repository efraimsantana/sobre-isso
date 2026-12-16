# Changelog

Versões do CN Endurance seguem [SemVer](https://semver.org/lang/pt-BR/) (`MAJOR.MINOR.PATCH`). Enquanto o produto
estiver em `0.x`, **MINOR** marca um conjunto de funcionalidades novas e **PATCH**, correções.

## Como lançar uma versão

1. Atualize `<Version>` em `BackEnd/src/CnEndurance.Web/CnEndurance.Web.csproj` (fonte única; o app exibe o valor
   no rodapé do perfil e na tela de login via `Infrastructure/AppVersion`).
2. Registre as mudanças abaixo, numa seção nova `## [x.y.z] - AAAA-MM-DD`.
3. Commit (`chore: versão x.y.z`) e tag: `git tag vx.y.z && git push origin vx.y.z` — o CI publica também a imagem
   `ghcr.io/<owner>/cnendurance-web:x.y.z`.

## [Não lançado]

## [0.3.1] - 2026-12-16

- Acesso aos planos de treino pelos atalhos de "Meus atletas" e pelo perfil do treinador.

## [0.3.0] - 2026-12-16

- Início do controle de versão: versão exibida no app (perfil e login).

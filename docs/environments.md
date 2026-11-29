# Ambientes

Desenvolvimento usa SQL Server dedicado no Compose e segredos locais. Homologação e produção exigem bancos, credenciais, volumes e configuração independentes. Não há deploy remoto configurado ou executado.

A imagem SQL Server Linux é suportada oficialmente em x86-64; Apple Silicon com emulação não é plataforma suportada pela Microsoft. Nesses Macs, use um SQL Server de desenvolvimento isolado em uma máquina x86-64 autorizada, com conexão privada e credenciais próprias; não use bancos de homologação ou produção. Consulte https://learn.microsoft.com/sql/linux/install-upgrade/quickstart-install-docker.

A tag fixada é 2022-CU11-ubuntu-22.04, documentada pela Microsoft como exemplo de versão específica. Ela deve ser atualizada e revalidada antes de publicação; licença e recursos devem ser confirmados em cada ambiente.

# Instalação do VFS Plugin

## Estrutura do Plugin

O plugin agora é **auto-contido** e inclui todas as dependências necessárias:

```
addons/vfs_plugin/
├── plugin.cfg              # Configuração do plugin
├── VFSPlugin.cs            # Entry point do editor
├── README.md               # Este arquivo
├── Editor/
│   └── VFSBrowserDock.cs   # Dock do navegador VFS
└── Core/                   # Dependências incluídas
    ├── SGImageLoader.cs    # Carregamento de imagens SG3/555
    └── Formats/
        ├── SGFile.cs       # Parsing de arquivos .sg3
        ├── SGBitmap.cs     # Records de bitmap
        ├── SGImage.cs      # Extração de imagens
        ├── SGSprite.cs     // Dados de sprite
        └── Util/
            ├── DataBuffer.cs    # Leitura binária
            └── FileCache.cs     # Cache de arquivos
```

## Como Usar em Outro Projeto

### Passo 1: Copiar Pasta do Plugin

Copie **toda** a pasta `addons/vfs_plugin/` para o seu projeto:

```bash
cp -r addons/vfs_plugin/ /path/to/your/project/addons/
```

### Passo 2: Copiar Runtime VFS

Copie os arquivos runtime para `Scripts/Core/VFS/`:

```bash
mkdir -p Scripts/Core/VFS/
cp Scripts/Core/VFS/*.cs Scripts/Core/VFS/README.md /path/to/your/project/Scripts/Core/VFS/
```

### Passo 3: Registrar Autoload

No Godot, vá em **Project Settings → Autoload** e adicione:

| Path | Name |
|------|------|
| `Scripts/Core/VFS/VFSRuntime.cs` | `VFSRuntime` |

### Passo 4: Habilitar Plugin

No Godot editor:
1. **Project → Tools → Plugins**
2. Encontre **"VFS Plugin"** na lista
3. Marque **"Enable"**

### Passo 5: Configurar Data Folder

Certifique-se de que sua pasta `Data/` contém arquivos `.sg3` e `.555`:

```text
res://Data/
├── Expansion.sg3
├── Expansion.555
├── Pharaoh.sg3
└── Pharaoh.555
```

### Passo 6: Inicializar no Código

```csharp
using Godot;
using Pharaoh.Core.VFS;

public partial class GameInitializer : Node
{
    public override void _Ready()
    {
        if (!VFSRuntime.Instance.Initialize())
        {
            GD.PrintErr("VFS initialization failed");
            return;
        }
        
        GD.Print("VFS initialized!");
    }
}
```

## Dependências

O plugin **NÃO requer** dependências externas além do Godot 4.6+ e .NET 6+.

Todas as classes necessárias estão incluídas na pasta `Core/`:
- ✅ SGImageLoader
- ✅ SGFile, SGBitmap, SGImage, SGSprite
- ✅ DataBuffer, FileCache

## Atualização

Para atualizar de uma versão anterior:

1. Delete a pasta `addons/vfs_plugin/` antiga
2. Copie a nova versão
3. Verifique se `Scripts/Core/VFS/` está atualizado
4. Rebuild do projeto: `dotnet build`

## Troubleshooting

### "VFSRuntime.Instance" não encontrado

Verifique se o autoload está registrado em **Project Settings → Autoload**.

### "Data folder not found"

Certifique-se de que a pasta `res://Data/` existe e contém arquivos `.sg3`.

### Erros de compilação

Execute:
```bash
dotnet clean
dotnet build
```

## Uso

Veja `README.md` principal para exemplos de uso.

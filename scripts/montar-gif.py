"""Monta os GIFs do Marketplace com os quadros do gravar-demo.ps1. Uso: python scripts/montar-gif.py (exige Pillow)."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

RAIZ = Path(__file__).resolve().parent.parent
QUADROS = RAIZ / "src/AspDepurador.Plugin/bin/demo"
DESTINO = RAIZ / "marketplace/images"
BORDA = 9  # Margem invisível da janela, onde aparece o que está atrás dela.
ALTURA_DA_LEGENDA = 52
FUNDO = (31, 41, 66)

DEPURACAO = [
    ("1-breakpoint", "1. Open an .asp page and set a breakpoint", 2600),
    ("2-conectado", "2. Press F5 and open the page in your browser", 3200),
    ("3-parou", "3. Visual Studio stops on the line and shows the variables", 3600),
    ("4-include", "4. F11 steps into the include file", 3000),
    ("5-passo", "5. F10 runs one line: tax is now 20", 3000),
    ("6-voltou", "6. Shift+F11 returns to the page: total is 120", 3600),
]


def abrir(nome):
    imagem = Image.open(QUADROS / f"{nome}.png").convert("RGB")
    return imagem.crop((BORDA, 1, imagem.width - BORDA, imagem.height - BORDA))


def legendar(imagem, texto):
    quadro = Image.new("RGB", (imagem.width, imagem.height + ALTURA_DA_LEGENDA), FUNDO)
    quadro.paste(imagem, (0, ALTURA_DA_LEGENDA))
    fonte = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 24)
    ImageDraw.Draw(quadro).text((20, ALTURA_DA_LEGENDA / 2), texto, font=fonte, fill="white", anchor="lm")
    return quadro


def salvar_gif(passos, arquivo):
    quadros = [legendar(abrir(nome), texto).quantize(255, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for nome, texto, _ in passos]
    quadros[0].save(arquivo, save_all=True, append_images=quadros[1:], duration=[tempo for _, _, tempo in passos], loop=0, optimize=True, disposal=1)


DESTINO.mkdir(parents=True, exist_ok=True)
salvar_gif(DEPURACAO, DESTINO / "debugging.gif")
if (QUADROS / "7-opcoes.png").exists():
    abrir("7-opcoes").crop((0, 0, 900, 330)).save(DESTINO / "options.png", optimize=True)
for arquivo in sorted(DESTINO.iterdir()):
    print(arquivo.name, arquivo.stat().st_size // 1024, "KB")

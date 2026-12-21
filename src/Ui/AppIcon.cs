// Ícone do MultiLink: bloco grafite (o fundo da interface) com três links que convergem num só.
// O mesmo desenho gera o ícone da bandeja (verde; com algum link caído, pedindo atenção ou desativado, só uma linha
// muda; vermelho e com as linhas cortadas sem nenhum funcionando; cinza desligado; e os quadros de
// "ligando/desligando") e o .ico do executável (build.ps1).
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace MultiLink.Ui
{
    public static class AppIcon
    {
        public static readonly Color On = Color.FromArgb(0x4c, 0xc3, 0x8a);    // --on da interface
        public static readonly Color Alert = Color.FromArgb(0xe5, 0x53, 0x4b); // --critical
        // pede atenção: mais claro que o --warn da interface (#d9a33a), para a linha se destacar das verdes também para
        // quem não distingue vermelho e verde (com o --warn, as duas viram quase o mesmo bege)
        public static readonly Color Warn = Color.FromArgb(0xf0, 0xc8, 0x50);
        public static readonly Color Off = Color.FromArgb(0x7d, 0x87, 0x92);   // --ink-3: desligado
        public static readonly Color Stopping = Color.FromArgb(0xc4, 0xcb, 0xd2); // aceso na animação de desligar
        static readonly Color Unlit = Color.FromArgb(0x4a, 0x52, 0x5c);       // --ink-4: links apagados na animação
        static readonly Color TileTop = Color.FromArgb(0x26, 0x2d, 0x36), TileBottom = Color.FromArgb(0x13, 0x17, 0x1c);

        static readonly int[] IcoSizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

        // Como cada link é desenhado: inteiro; cortado antes do nó, como um cabo solto (caído); com uma falha no meio
        // (pedindo atenção). A forma distingue os estados também para quem não distingue as cores.
        const int Whole = 0, Cut = 1, Gap = 2;

        // Desenha numa grade de 64 unidades; em tamanhos pequenos os traços engrossam para continuar legíveis.
        // hollowHub: nó de saída vazado também na bandeja (desligado), para não depender só da cor.
        public static Bitmap Render(int size, Color accent, bool hollowHub = false)
        {
            return Draw(size, new[] { accent, accent, accent }, new int[3], accent, hollowHub);
        }

        // Nenhum link funcionando: os três vermelhos e cortados. Só pela cor, para protanopia e deuteranopia, o vermelho
        // e o verde viram o mesmo tom, e o ícone ficaria igual ao normal.
        public static Bitmap RenderAllDown(int size)
        {
            return Draw(size, new[] { Alert, Alert, Alert }, new[] { Cut, Cut, Cut }, Alert, false);
        }

        // Quadro da animação de ligando/desligando na bandeja: um dos três links aceso (litInput, de cima para baixo) e
        // o nó de saída aceso; os outros dois apagados. Passando pelos três, parece o tráfego entrando.
        public static Bitmap RenderBusyFrame(int size, Color lit, int litInput)
        {
            var inputs = new[] { Unlit, Unlit, Unlit };
            inputs[litInput] = lit;
            return Draw(size, inputs, new int[3], lit, false);
        }

        // Ligado, com algum link fora. As três linhas mostram os estados presentes, não um link cada: com muitos links,
        // uma linha por link não caberia em 16 px. De baixo para cima: apagada (algum desativado por você), vermelha e
        // cortada antes do nó (algum caiu), âmbar com uma falha no meio (algum perdendo pacotes ou fora do roteamento);
        // as que sobram, verdes. O nó de saída segue verde: ainda há internet.
        public static Bitmap RenderPartial(int size, bool down, bool off, bool attention)
        {
            var inputs = new[] { On, On, On };
            var shapes = new int[3];
            int slot = 2;
            if (off) inputs[slot--] = Unlit;
            if (down) { inputs[slot] = Alert; shapes[slot--] = Cut; }
            if (attention) { inputs[slot] = Warn; shapes[slot] = Gap; }
            return Draw(size, inputs, shapes, On, false);
        }

        static Bitmap Draw(int size, Color[] inputs, int[] shapes, Color hub, bool hollowHub)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.Clear(Color.Transparent);
                graphics.ScaleTransform(size / 64f, size / 64f);
                bool small = size <= 24;
                DrawTile(graphics, small);
                DrawLinks(graphics, small, inputs, shapes, hub, hollowHub);
            }
            return bitmap;
        }

        // Bloco grafite com luz vinda de cima.
        static void DrawTile(Graphics graphics, bool small)
        {
            using (var tile = small ? Rounded(new RectangleF(0, 0, 64, 64), 13) : Rounded(new RectangleF(2, 2, 60, 60), 15))
            {
                using (var fill = new LinearGradientBrush(new PointF(0, 2), new PointF(0, 62), TileTop, TileBottom))
                    graphics.FillPath(fill, tile);
                if (!small)
                    using (var edge = new Pen(Color.FromArgb(40, 255, 255, 255), 1.5f))
                        graphics.DrawPath(edge, tile);
            }
        }

        // Três links entrando no mesmo ponto, um em cada cor de inputs (de cima para baixo) e na forma de shapes. Nos
        // tamanhos da bandeja: desenho maior, nós mais afastados e linhas retas (curvas viram borrão).
        static void DrawLinks(Graphics graphics, bool small, Color[] inputs, int[] shapes, Color accent, bool hollowHub)
        {
            const float CutAt = 0.4f;                   // fração do caminho até o nó onde a linha cortada para
            const float GapFrom = 0.3f, GapTo = 0.48f;  // trecho sem linha na falha (em 16 px, uns 2 px): perto do começo,
                                                       // para o resto da linha aparecer antes do nó
            float stroke = small ? 7f : 4.5f, inputRadius = small ? 6.5f : 4.5f, hubRadius = small ? 10f : 7.5f;
            float left = small ? 15 : 18;
            var hub = new PointF(small ? 47 : 44, 32);
            float[] inputsY = small ? new float[] { 14, 32, 50 } : new float[] { 17, 32, 47 };

            // as de outra cor primeiro: as da cor do nó ficam por cima onde as linhas se encontram. A com falha vai por
            // cima de todas: escondido sob as outras, o fim dela sumiria e ela pareceria cortada (caído)
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < inputsY.Length; i++)
                {
                    if ((inputs[i] == accent || shapes[i] == Gap) != (pass == 1)) continue;
                    float y = inputsY[i];
                    // reta nos tamanhos pequenos e na do meio; nas outras, curva (pontos de controle em x = 31)
                    var curve = small || y == 32
                        ? new[] { new PointF(left, y), Lerp(new PointF(left, y), hub, 1 / 3f), Lerp(new PointF(left, y), hub, 2 / 3f), hub }
                        : new[] { new PointF(left, y), new PointF(31, y), new PointF(31, hub.Y), hub };
                    if (shapes[i] == Gap)
                    {
                        // pontas retas na falha: com pontas redondas, ela se fecharia nos tamanhos da bandeja
                        DrawPart(graphics, inputs[i], stroke, curve, 0, GapFrom, LineCap.Round, LineCap.Flat);
                        DrawPart(graphics, inputs[i], stroke, curve, GapTo, 1, LineCap.Flat, LineCap.Round);
                    }
                    else DrawPart(graphics, inputs[i], stroke, curve, 0, shapes[i] == Cut ? CutAt : 1, LineCap.Round, LineCap.Round);
                    using (var brush = new SolidBrush(inputs[i]))
                        graphics.FillEllipse(brush, left - inputRadius, y - inputRadius, inputRadius * 2, inputRadius * 2);
                }

            using (var brush = new SolidBrush(accent))
                graphics.FillEllipse(brush, hub.X - hubRadius, hub.Y - hubRadius, hubRadius * 2, hubRadius * 2);
            // miolo escuro no nó de saída: dá leitura de "conector" nos tamanhos maiores e marca o desligado na bandeja
            float holeRadius = small ? (hollowHub ? 5f : 0f) : 3f;
            if (holeRadius > 0)
                using (var hole = new SolidBrush(TileBottom))
                    graphics.FillEllipse(hole, hub.X - holeRadius, hub.Y - holeRadius, holeRadius * 2, holeRadius * 2);
        }

        // O trecho da curva entre from e to (frações do caminho), pela divisão de de Casteljau.
        static void DrawPart(Graphics graphics, Color color, float stroke, PointF[] curve, float from, float to, LineCap start, LineCap end)
        {
            var head = Split(curve, to, true);                                 // do começo até "to"
            var part = from > 0 ? Split(head, from / to, false) : head;        // dele, o que vem depois de "from"
            using (var pen = new Pen(color, stroke) { StartCap = start, EndCap = end })
                graphics.DrawBezier(pen, part[0], part[1], part[2], part[3]);
        }

        // Divide a curva em t e devolve a primeira parte (first) ou a segunda.
        static PointF[] Split(PointF[] p, float t, bool first)
        {
            PointF a = Lerp(p[0], p[1], t), b = Lerp(p[1], p[2], t), c = Lerp(p[2], p[3], t);
            PointF ab = Lerp(a, b, t), bc = Lerp(b, c, t), mid = Lerp(ab, bc, t);
            return first ? new[] { p[0], a, ab, mid } : new[] { mid, bc, c, p[3] };
        }

        static PointF Lerp(PointF from, PointF to, float t)
        {
            return new PointF(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
        }

        static GraphicsPath Rounded(RectangleF rectangle, float radius)
        {
            float diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90);
            path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90);
            path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        // .ico com todos os tamanhos, para o Windows escolher o certo em cada DPI. Só o 256 vai em PNG;
        // os menores vão em bitmap clássico (DIB), porque quem lê o ícone sem decodificador de PNG
        // (ex.: a lista de downloads do Edge/Chrome, num processo isolado) mostraria o ícone genérico.
        public static byte[] IcoBytes(Color accent)
        {
            var images = new byte[IcoSizes.Length][];
            for (int i = 0; i < IcoSizes.Length; i++)
                using (var bitmap = Render(IcoSizes[i], accent))
                {
                    if (IcoSizes[i] < 256) { images[i] = Dib(bitmap); continue; }
                    using (var png = new MemoryStream())
                    {
                        bitmap.Save(png, ImageFormat.Png);
                        images[i] = png.ToArray();
                    }
                }
            using (var output = new MemoryStream())
            using (var writer = new BinaryWriter(output))
            {
                // ICONDIR: reservado, tipo 1 (ícone), quantidade
                writer.Write((short)0); writer.Write((short)1); writer.Write((short)IcoSizes.Length);
                int offset = 6 + 16 * IcoSizes.Length;
                for (int i = 0; i < IcoSizes.Length; i++)
                {
                    // ICONDIRENTRY: largura e altura (0 = 256), cores, reservado, planos, bits por pixel, tamanho, posição
                    byte side = (byte)(IcoSizes[i] >= 256 ? 0 : IcoSizes[i]);
                    writer.Write(side); writer.Write(side);
                    writer.Write((byte)0); writer.Write((byte)0);
                    writer.Write((short)1); writer.Write((short)32);
                    writer.Write(images[i].Length); writer.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var image in images) writer.Write(image);
                writer.Flush();
                return output.ToArray();
            }
        }

        // Imagem de ícone em DIB: BITMAPINFOHEADER (altura dobrada: cor + máscara), pixels BGRA de baixo
        // para cima e máscara AND de 1 bit (linhas alinhadas a 4 bytes; 1 = transparente).
        static byte[] Dib(Bitmap bitmap)
        {
            int size = bitmap.Width, maskStride = ((size + 31) / 32) * 4;
            using (var output = new MemoryStream())
            using (var writer = new BinaryWriter(output))
            {
                writer.Write(40); writer.Write(size); writer.Write(size * 2);
                writer.Write((short)1); writer.Write((short)32);
                writer.Write(0); writer.Write(size * size * 4 + maskStride * size);
                writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
                for (int y = size - 1; y >= 0; y--)
                    for (int x = 0; x < size; x++)
                    {
                        var c = bitmap.GetPixel(x, y);
                        writer.Write(c.B); writer.Write(c.G); writer.Write(c.R); writer.Write(c.A);
                    }
                for (int y = size - 1; y >= 0; y--)
                {
                    var row = new byte[maskStride];
                    for (int x = 0; x < size; x++)
                        if (bitmap.GetPixel(x, y).A == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                    writer.Write(row);
                }
                writer.Flush();
                return output.ToArray();
            }
        }

        public static void WriteIco(string path) { File.WriteAllBytes(path, IcoBytes(On)); }
    }
}

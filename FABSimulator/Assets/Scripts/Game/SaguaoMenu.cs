using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FABSim.Game
{
    // Tela de entrada e tela "Contribua para o jogo". As configuracoes ficam em SaguaoConfig.cs.
    public sealed partial class Saguao
    {
        public const int Entrada = -1, Contribuicao = -2;
        const string Repositorio = "https://github.com/GuilhermeFCardoso/FSDS";
        static readonly Color Ouro = new Color(1f, 0.84f, 0.2f), Mata = new Color(0.1f, 0.66f, 0.34f), Cinza = new Color(0.72f, 0.78f, 0.85f), Apagado = new Color(0.62f, 0.7f, 0.8f);

        static readonly (string secao, string titulo, string url)[] Links =
        {
            ("GitHub", "Repositório do jogo", Repositorio),
            (null, "Relatar um problema ou sugerir uma ideia", Repositorio + "/issues"),
            (null, "Enviar código por pull request", Repositorio + "/pulls"),
            (null, "Créditos completos e alterações nos modelos", Repositorio + "/blob/main/docs/creditos.md"),
            ("Dados e serviços", "Aeronaves · Força Aérea Brasileira", "https://www.fab.mil.br"),
            (null, "Terreno · Cesium ion", "https://cesium.com/platform/cesium-ion/"),
            (null, "Pistas · © colaboradores do OpenStreetMap (ODbL)", "https://www.openstreetmap.org/copyright"),
            (null, "Aeródromos · OurAirports (domínio público)", "https://davidmegginson.github.io/ourairports-data/"),
            (null, "Pistas e balizamento · ROTAER (AISWEB/DECEA)", "https://aisweb.decea.mil.br"),
            (null, "Tempo · Open-Meteo.com (CC BY 4.0)", "https://open-meteo.com"),
            (null, "Ruas e táxis · OpenFreeMap © OpenMapTiles", "https://openfreemap.org"),
            (null, "Luzes noturnas · NASA GIBS Black Marble", "https://earthdata.nasa.gov/gibs"),
            (null, "Relevo · Terrain Tiles (AWS Open Data)", "https://registry.opendata.aws/terrain-tiles/"),
            (null, "Tráfego aéreo · adsb.lol (ODbL)", "https://adsb.lol"),
            (null, "Tráfego aéreo · adsb.fi", "https://adsb.fi"),
            ("Modelos 3D (alguns repintados para o jogo)", "F-39E · ngkoret · CC BY 4.0", "https://sketchfab.com/3d-models/saab-jas-39a-gripen-detailed-cockpit-f4646ccf489341c28c4118de38feface"),
            (null, "F-39E ala · bohmerang · CC BY-NC-SA 4.0", "https://sketchfab.com/3d-models/03d4f4f0f7e94f469299ba7db4c707c4"),
            (null, "A-29 Super Tucano · KOG_THORNS · CC BY 4.0", "https://sketchfab.com/3d-models/emb-314-a-29-super-tucano-017824164b9e40749a67b87edbbcab92"),
            (null, "KC-390 · KOG_THORNS · CC BY 4.0", "https://sketchfab.com/3d-models/embraer-kc-390-millennium-ed745ffba2fe45b796cbc833116e3adc"),
            (null, "F/A-18E/F · andertan · CC BY 4.0", "https://sketchfab.com/3d-models/f71e9fea01e24fea9b1b380161d21d38"),
            (null, "F-22 Raptor · andertan · CC BY 4.0", "https://sketchfab.com/3d-models/7e7b3c372e374dda98e70208d09cfdcf"),
            (null, "P-8 Poseidon · Muhamad Mirza Arrafi · CC BY 4.0", "https://sketchfab.com/3d-models/3fc134024b69403bb5df5ab3aff48919"),
            (null, "SH-60B Seahawk · Muhamad Mirza Arrafi · CC BY 4.0", "https://sketchfab.com/3d-models/558373489bc145e292342efbe4b982ed"),
            (null, "CH-47 Chinook · Muhamad Mirza Arrafi · CC BY 4.0", "https://sketchfab.com/3d-models/cdac73e931f6482e86960a326fef73bf"),
            (null, "Mirage III · Spark_Customs · CC BY 4.0", "https://sketchfab.com/3d-models/9e61e04aa3a14159a6fe2f70b40fb8f2"),
            (null, "A-4X Skyhawk · pandoraskitten · CC BY 4.0", "https://sketchfab.com/3d-models/7b1cf9730fed43b3b4b94b37cb6677fa"),
            (null, "Cessna 172 · osmosikum · CC BY 4.0", "https://sketchfab.com/3d-models/cedc8a07370747f7b0d14400cdf2faf9"),
            (null, "Cessna 421 · helijah · CC BY 4.0", "https://sketchfab.com/3d-models/3d933b6fd5b447dfbc65d05228bbe902"),
            (null, "Fragata Tamandaré · ammar_ssr · uso pessoal", "https://sketchfab.com/3d-models/8443b68bc2a847b0a5fcd039ba24ef7f"),
            (null, "737 MAX 8 · AMPG (AMGP3D) · CC BY 4.0", "https://sketchfab.com/3d-models/737-max-8-free-197ae72ceb5441efa91b8bdc2ee37050"),
            (null, "737-800 · manilov.ap · CC BY 4.0", "https://sketchfab.com/3d-models/boeing737-259de41be0c7410e86b7e79be33d6b3a"),
            (null, "A320 · Dave Love (Tyler_Dave) · CC BY 4.0", "https://sketchfab.com/3d-models/bulgaria-air-airbus-a320-214-ab1d295a30c1477eb8a81b072b5fbf06"),
            (null, "E-Jet · car66254 · CC BY 4.0", "https://sketchfab.com/3d-models/b9775b02756b4eadab7c01f680eab3e7"),
            (null, "787-9 · Nobilis 2 (nobilishornet2) · CC BY 4.0", "https://sketchfab.com/3d-models/boeing-787-9-b6711e2e698e4e469675c1154a50b7a3"),
            ("Fotos de referência", "Cabine do Gripen · Ministério da Defesa · CC BY 3.0", "https://commons.wikimedia.org/wiki/File:GripenNG_cockpit_br.png"),
            (null, "Simulador do Super Tucano · USAF · domínio público", "https://commons.wikimedia.org/wiki/File:Super_Cucano_Flight_Simulator.png"),
            (null, "Cabine do KC-390 · Fernando Xavier · CC BY-SA 4.0", "https://commons.wikimedia.org/wiki/File:KC-390_cockpit.png"),
        };

        readonly List<(VisualElement item, Action<bool> realce)> itens = new List<(VisualElement, Action<bool>)>();
        VisualElement entrada;
        ScrollView lista;
        Texture2D degrade;

        void CriarCamadaEntrada()
        {
            degrade = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++) degrade.SetPixel(x, 0, new Color(1, 1, 1, 1 - Mathf.SmoothStep(0.25f, 1, x / 255f)));
            degrade.Apply();
            entrada = new VisualElement { pickingMode = PickingMode.Ignore };
            entrada.style.position = Position.Absolute;
            entrada.style.left = 0; entrada.style.top = 0; entrada.style.bottom = 0; entrada.style.right = 0;
            root.Add(entrada);
        }

        // Monta a tela de entrada ou a de contribuicao; devolve falso nas telas do saguao.
        bool MostrarEntrada()
        {
            bool fora = Tela < 0;
            entrada.Clear(); itens.Clear(); lista = null;
            entrada.style.display = fora ? DisplayStyle.Flex : DisplayStyle.None;
            head.style.display = left.style.display = right.style.display = passo.style.display = fora ? DisplayStyle.None : DisplayStyle.Flex;
            if (!fora) return false;

            var sombra = Bloco(entrada, 0, 0, Tela == Entrada ? 1150 : 1500);
            sombra.style.bottom = 0;
            sombra.style.backgroundImage = new StyleBackground(degrade);
            sombra.style.unityBackgroundImageTintColor = new Color(0.01f, 0.03f, 0.06f, 0.95f);
            sombra.pickingMode = PickingMode.Ignore;
            if (Tela == Entrada) MontarMenu(); else if (Tela == Configuracoes) MontarConfiguracoes(); else MontarContribuicao();
            Selecionar(row);
            if (Tela == Configuracoes) { var l = lista; var y = rolagem; l.schedule.Execute(() => l.scrollOffset = new Vector2(0, y)).ExecuteLater(30); }
            return true;
        }

        void MontarMenu()
        {
            var topo = Bloco(entrada, 100, 120, 900);
            Texto(topo, "FAB SIMULATOR", 78, Color.white, true, 6);
            Texto(topo, "DEFENDENDO A SOBERANIA NACIONAL", 20, Apagado, false, 7);
            var faixa = new VisualElement(); faixa.style.flexDirection = FlexDirection.Row; faixa.style.marginTop = 18;
            foreach (var (cor, largura) in new[] { (Mata, 120), (Ouro, 60), (Azul, 30) })
            {
                var f = new VisualElement(); f.style.width = largura; f.style.height = 5; f.style.marginRight = 6; f.style.backgroundColor = cor;
                faixa.Add(f);
            }
            topo.Add(faixa);

            var botoes = Bloco(entrada, 100, 390, 600);
            BotaoMenu(botoes, 0, "INICIAR MISSÃO", "Escolher aeronave, armamento e missão");
            BotaoMenu(botoes, 1, "CONFIGURAÇÕES", "Teclado, joystick e HOTAS");
            BotaoMenu(botoes, 2, "CONTRIBUA PARA O JOGO", "GitHub, créditos e referências");
            BotaoMenu(botoes, 3, "SAIR", "Fechar o simulador");

            var rodape = Bloco(entrada, 100, 0, 900);
            rodape.style.top = StyleKeyword.Auto; rodape.style.bottom = 40;
            Texto(rodape, "↑↓ / D-pad escolher      Enter / A confirmar", 16, Apagado, false, 1);
        }

        void BotaoMenu(VisualElement parent, int indice, string nome, string descricao)
        {
            var b = new VisualElement();
            b.style.height = 96; b.style.marginBottom = 14; b.style.flexDirection = FlexDirection.Row; b.style.alignItems = Align.Center;
            b.style.paddingLeft = 28; b.style.paddingRight = 26; b.style.borderLeftWidth = 6;
            b.style.backgroundImage = new StyleBackground(degrade);
            Arredondar(b, 6);
            Animar(b);
            var textos = new VisualElement { pickingMode = PickingMode.Ignore }; textos.style.flexGrow = 1;
            var titulo = Texto(textos, nome, 30, Color.white, true, 3);
            var sub = Texto(textos, descricao, 16, Apagado, false, 0);
            b.Add(textos);
            var seta = Texto(b, "›", 46, Ouro, true, 0);
            Ligar(b, indice, on =>
            {
                b.style.translate = new Translate(on ? 22 : 0, 0);
                b.style.unityBackgroundImageTintColor = on ? new Color(Azul.r, Azul.g, Azul.b, 0.62f) : new Color(1, 1, 1, 0.09f);
                b.style.borderLeftColor = on ? Ouro : new Color(1, 1, 1, 0.18f);
                titulo.style.color = on ? Color.white : Cinza;
                sub.style.color = on ? Color.white : Apagado;
                seta.style.opacity = on ? 1 : 0;
            });
            parent.Add(b);
        }

        void MontarContribuicao()
        {
            var painel = Bloco(entrada, 100, 70, 860);
            painel.style.bottom = 40;
            Texto(painel, "CONTRIBUA PARA O JOGO", 40, Color.white, true, 3);
            var texto = Texto(painel, "O FAB Simulator tem o código aberto no GitHub. Relate falhas, sugira missões ou envie código e modelos 3D com licença livre.", 18, Cinza, false, 0);
            texto.style.marginTop = 8; texto.style.marginBottom = 12;
            lista = new ScrollView { verticalScrollerVisibility = ScrollerVisibility.Hidden }; lista.style.flexGrow = 1; painel.Add(lista);
            for (int i = 0; i < Links.Length; i++)
            {
                var (secao, nome, url) = Links[i];
                if (secao != null) { var s = Texto(lista, secao.ToUpperInvariant(), 15, Ouro, true, 3); s.style.marginTop = 16; s.style.marginBottom = 8; }
                var linha = new VisualElement();
                linha.style.paddingLeft = 16; linha.style.paddingTop = 8; linha.style.paddingBottom = 8; linha.style.marginBottom = 5; linha.style.marginRight = 14; linha.style.borderLeftWidth = 4;
                Arredondar(linha, 5);
                Animar(linha);
                Texto(linha, nome, 19, Color.white, true, 0);
                Texto(linha, url.Replace("https://", ""), 13, Apagado, false, 0).style.overflow = Overflow.Hidden;
                Ligar(linha, i, on =>
                {
                    linha.style.backgroundColor = on ? new Color(Azul.r, Azul.g, Azul.b, 0.4f) : new Color(1, 1, 1, 0.05f);
                    linha.style.borderLeftColor = on ? Ouro : new Color(0, 0, 0, 0);
                });
                lista.Add(linha);
            }
            Botao(painel, "‹  VOLTAR", Cinza, Back);
        }

        void Ligar(VisualElement item, int indice, Action<bool> realce)
        {
            item.RegisterCallback<PointerEnterEvent>(_ => { if (Capturando) return; row = indice; Realcar(); });
            item.RegisterCallback<ClickEvent>(_ => { if (Capturando) return; row = indice; Confirmar(); });
            itens.Add((item, realce));
        }

        public void Selecionar(int linha)
        {
            if (itens.Count == 0) return;
            row = (linha % itens.Count + itens.Count) % itens.Count;
            Realcar();
            var alvo = itens[row].item;
            if (lista != null && lista.contentContainer.Contains(alvo)) lista.schedule.Execute(() => lista.ScrollTo(alvo));
        }

        void Realcar() { for (int i = 0; i < itens.Count; i++) itens[i].realce(i == row); }

        void Confirmar()
        {
            if (Tela == Contribuicao) { Application.OpenURL(Links[row].url); return; }
            if (Tela == Configuracoes) { ConfirmarConfiguracao(); return; }
            if (row == 3) { Sair(); return; }
            Tela = row == 0 ? 0 : row == 1 ? Configuracoes : Contribuicao;
            row = 0; rolagem = 0; mensagem = "";
            Build();
        }

        static void Sair()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static VisualElement Bloco(VisualElement parent, float x, float y, float largura)
        {
            var v = new VisualElement();
            v.style.position = Position.Absolute; v.style.left = x; v.style.top = y; v.style.width = largura;
            parent.Add(v);
            return v;
        }

        static Label Texto(VisualElement parent, string texto, float tamanho, Color cor, bool negrito, float espacamento)
        {
            var l = Lbl(parent, texto, tamanho, cor, negrito);
            l.pickingMode = PickingMode.Ignore;
            l.style.letterSpacing = espacamento;
            l.style.marginLeft = 0; l.style.paddingLeft = 0;
            return l;
        }

        static void Arredondar(VisualElement v, float r)
        {
            v.style.borderTopLeftRadius = r; v.style.borderTopRightRadius = r; v.style.borderBottomLeftRadius = r; v.style.borderBottomRightRadius = r;
        }

        static void Animar(VisualElement v)
        {
            v.style.transitionProperty = new List<StylePropertyName> { "translate", "scale", "background-color", "-unity-background-image-tint-color", "border-left-color" };
            v.style.transitionDuration = new List<TimeValue> { new TimeValue(160, TimeUnit.Millisecond) };
            v.style.transitionTimingFunction = new List<EasingFunction> { new EasingFunction(EasingMode.EaseOutCubic) };
        }
    }
}

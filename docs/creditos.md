# Créditos e fontes

Dados de aeródromos e pistas usados em `FABSimulator/Assets/StreamingAssets/Data/bases.json`. Uso apenas em simulação, nunca para navegação real.

## Atribuição obrigatória

- **OpenStreetMap:** © colaboradores do OpenStreetMap, dados sob a licença Open Database License (ODbL) 1.0. https://www.openstreetmap.org/copyright
  Consulta feita pela API Overpass (`aeroway=runway`) em 2026-11-02. Os campos `cabeceira_a`, `cabeceira_b`, `rumo_verdadeiro` e `comprimento_osm_m` derivam da geometria do OSM.
- **OurAirports:** nomes, coordenadas do aeródromo, elevação, comprimento e largura publicados das pistas. Dados dedicados ao domínio público. https://davidmegginson.github.io/ourairports-data/
- **ROTAER (AISWEB/DECEA):** comprimento, largura, piso, cabeceiras deslocadas e auxílios luminosos de cada pista, consultados em 2026-12-13. https://aisweb.decea.mil.br
- **Consultados durante o jogo:** tempo atual de [Open-Meteo.com](https://open-meteo.com) (CC BY 4.0, uso não comercial); ruas, pistas de táxi e pátios de [OpenFreeMap](https://openfreemap.org) © OpenMapTiles, dados © colaboradores do OpenStreetMap; luzes noturnas da imagem Black Marble do NASA GIBS; relevo dos Terrain Tiles da AWS Open Data (Mapzen).

> Atenção jurídica (revisar antes de distribuir): o ODbL exige que uma base de dados derivada seja disponibilizada sob a mesma licença. `bases.json` mistura dados do OSM e do OurAirports e deve ser tratado como base derivada se for distribuído publicamente. Isto não é parecer jurídico.

## Método

1. Aeródromos e pistas publicadas: OurAirports (`airports.csv`, `runways.csv`), ignorando pistas fechadas e helipontos.
2. Geometria: ways OSM com `aeroway=runway` num raio de 5 km de cada aeródromo, casadas pela designação (ex.: 06L/24R). Ways fragmentadas foram unidas por proximidade de extremos (< 40 m); as cabeceiras são os dois pontos mais distantes da cadeia.
3. Cabeceira A/B: atribuída pela proximidade da proa a partir de cada ponta com o número da cabeceira (declinação magnética aceita na comparação). `rumo_verdadeiro` é a proa geodésica de A para B.
4. Origem de cada pista: o campo `fonte` de cada item de `bases.json`. As cabeceiras do OurAirports não foram usadas, pois faltam em várias bases militares.

## Validação de comprimento (diferença acima de 100 m)

Comprimento calculado do OSM (haversine entre as cabeceiras) contra o publicado no OurAirports. Estas pistas têm `geometria_divergente: true` em `bases.json`; as cabeceiras delas são aproximadas até conferência manual.

| ICAO | Pista | Publicado (m) | OSM (m) | Diferença (m) |
|---|---|---|---|---|
| SBAN | 06L/24R | 3300 | 4008 | +708 |
| SBCO | 13/31 | 2751 | 3437 | +686 |
| SBMN | 9/27 | 2170 | 2310 | +140 |
| SBSM | 02/20 | 1414 | 1803 | +389 |
| SBFZ | 13/31 | 2755 | 2871 | +116 |

Outra divergência: em SBEG 11/29, o rumo verdadeiro do OSM (90,1°) difere em mais de 2° do `le_heading_degT` do OurAirports (106°). O OSM coincide com as próprias coordenadas das cabeceiras do OurAirports, então o campo de rumo do OurAirports parece inconsistente. Foi mantido o OSM.

## Todas as pistas

| ICAO | Pista | Publicado (m) | OSM (m) | Diferença (m) | Ways OSM |
|---|---|---|---|---|---|
| SBAN | 06L/24R | 3300 | 4008 | +708 | 30787911 |
| SBAN | 06R/24L | 2233 | 2253 | +20 | 288077976 |
| SBBE | 03/21 | 1830 | 1838 | +8 | 19997695 |
| SBBE | 07/25 | 2800 | 2861 | +61 | 19997693 |
| SBBV | 8/26 | 2700 | 2788 | +88 | 34799124,785968251 |
| SBBR | 11L/29R | 3200 | 3196 | -4 | 12302442,1065696938 |
| SBBR | 11R/29L | 3300 | 3292 | -8 | 48958839,1065696937 |
| SBCG | 06/24 | 2600 | 2599 | -1 | 800983696 |
| SBCO | 13/31 | 2751 | 3437 | +686 | 13487276 |
| SBMN | 9/27 | 2170 | 2310 | +140 | 23955290 |
| SBNT | 12/30 | 1825 | 1816 | -9 | 19998381 |
| SBNT | 16L/34R | 2600 | 2611 | +11 | 19998382 |
| SBNT | 16R/34L | 1800 | 1805 | +5 | 183971015 |
| SBPV | 1/19 | 2400 | 2462 | +62 | 55356808 |
| SBSC | 5/23 | 2739 | 2752 | +13 | 40089639 |
| SBSM | 02/20 | 1414 | 1803 | +389 | 36912673 |
| SBSM | 11/29 | 2694 | 2685 | -9 | 110663413 |
| SBGL | 10/28 | 4000 | 3996 | -4 | 12291112 |
| SBGL | 15/33 | 3180 | 3183 | +3 | 12291116,1356281630,1356281631 |
| SBGR | 10L/28R | 3700 | 3694 | -6 | 5367900,510285454,1388686363,1388686360,510285450 |
| SBGR | 10R/28L | 3000 | 2996 | -4 | 5367899,1388686342 |
| SBKP | 15/33 | 3240 | 3241 | +1 | 10492703,1240952238 |
| SBEG | 11/29 | 2700 | 2691 | -9 | 281372114 |
| SBRF | 18/36 | 3007 | 2946 | -61 | 22732877 |
| SBSV | 10/28 | 3005 | 3004 | -1 | 12331758,1062856298,1062856300 |
| SBSV | 17/35 | 1520 | 1532 | +12 | 12331757 |
| SBPA | 11/29 | 3200 | 3248 | +48 | 13487289 |
| SBFZ | 13/31 | 2755 | 2871 | +116 | 24330814 |
| SBCF | 16/34 | 3600 | 3631 | +31 | 5121266 |

## Modelos 3D e fotos

Itens aprovados em 2026-11-02 (ainda não baixados). Atribuição exigida em créditos do jogo.

| Uso | Obra | Autor | Licença | Link |
|---|---|---|---|---|
| Modelo F-39E | SAAB Jas 39A Gripen (Detailed Cockpit) | ngkoret | CC BY 4.0 | https://sketchfab.com/3d-models/saab-jas-39a-gripen-detailed-cockpit-f4646ccf489341c28c4118de38feface |
| Modelo A-29 | EMB-314 / A-29 "Super Tucano" | KOG_THORNS | CC BY 4.0 | https://sketchfab.com/3d-models/emb-314-a-29-super-tucano-017824164b9e40749a67b87edbbcab92 |
| Modelo KC-390 | Embraer KC-390 "Millennium" | KOG_THORNS | CC BY 4.0 | https://sketchfab.com/3d-models/embraer-kc-390-millennium-ed745ffba2fe45b796cbc833116e3adc |
| Foto cabine F-39E | GripenNG cockpit br.png | Brazilian Ministry of Defense | CC BY 3.0 | https://commons.wikimedia.org/wiki/File:GripenNG_cockpit_br.png |
| Foto cabine A-29 | Super Cucano Flight Simulator.png | USAF / Master Sgt. Jeffrey Allen | Domínio público | https://commons.wikimedia.org/wiki/File:Super_Cucano_Flight_Simulator.png |
| Inimigo EUA (caça) | Boeing F/A-18E/F "Super Hornet" | andertan | CC BY 4.0 | https://sketchfab.com/3d-models/f71e9fea01e24fea9b1b380161d21d38 |
| Inimigo EUA (reconhecimento) | Boeing P-8 Poseidon | Muhamad Mirza Arrafi | CC BY 4.0 | https://sketchfab.com/3d-models/3fc134024b69403bb5df5ab3aff48919 |
| Inimigo Argentina (caça) | Dassault Mirage III | Spark_Customs | CC BY 4.0 | https://sketchfab.com/3d-models/9e61e04aa3a14159a6fe2f70b40fb8f2 |
| Inimigo Argentina (ataque) | A-4X Ultra Skyhawk | pandoraskitten | CC BY 4.0 | https://sketchfab.com/3d-models/7b1cf9730fed43b3b4b94b37cb6677fa |
| Narcotráfico (monomotor) | Plane (Cessna 172) | osmosikum | CC BY 4.0 | https://sketchfab.com/3d-models/cedc8a07370747f7b0d14400cdf2faf9 |
| Narcotráfico (bimotor) | Cessna 421 Golden Eagle | helijah | CC BY 4.0 | https://sketchfab.com/3d-models/3d933b6fd5b447dfbc65d05228bbe902 |
| Inimigo EUA (helicóptero, missão "Não vai ter Golpe") | SH-60B Seahawk Helicopter | Muhamad Mirza Arrafi | CC BY 4.0 (conferido na página do Sketchfab em 2026-11-03) | https://sketchfab.com/3d-models/558373489bc145e292342efbe4b982ed |
| Inimigo EUA (helicóptero de carga, missão "Não vai ter Golpe") | Boeing CH-47 Chinook Military Transport Aircraft | Muhamad Mirza Arrafi | CC BY 4.0 (conferido na página do Sketchfab em 2026-11-03) | https://sketchfab.com/3d-models/cdac73e931f6482e86960a326fef73bf |
| Inimigo EUA (alta dificuldade) | Lockheed Martin F-22 "Raptor" | andertan | CC BY 4.0 (conferido na página do Sketchfab em 2026-11-02) | https://sketchfab.com/3d-models/7e7b3c372e374dda98e70208d09cfdcf |
| Ala do F-39E (em uso) | Saab JAS 39 Gripen - Fighter Jet - Free | bohmerang | CC BY-NC-SA 4.0 (conferido na página em 2026-11-02). **Só uso pessoal e não comercial: não distribuir nem vender o jogo com este modelo; obras derivadas também em NC-SA.** | https://sketchfab.com/3d-models/03d4f4f0f7e94f469299ba7db4c707c4 |
| Ala do F-39E (reserva, livre) | Saab Jas 39 Gripen | urgo | CC BY 4.0 (conferido na página do Sketchfab em 2026-11-02) | https://sketchfab.com/3d-models/3c90b2acdf204599b45bf91a09740be9 |
| Navio (fragata Tamandaré) | Tamandare Frigate | ammar_ssr (re-upload: a descrição diz "not mine") | CC BY 4.0 (não confiável: autoria original desconhecida; só uso pessoal, não distribuir nem comercializar). Versão em uso: helicóptero removido (obra derivada, 966 mil polígonos) | https://sketchfab.com/3d-models/8443b68bc2a847b0a5fcd039ba24ef7f |
| Tráfego civil (737 MAX 8) | 737 Max-8 (Free) | AMPG (AMGP3D) | CC BY 4.0 (conferido na página do Sketchfab em 2026-12-05) | https://sketchfab.com/3d-models/737-max-8-free-197ae72ceb5441efa91b8bdc2ee37050 |
| Tráfego civil (737-800) | Boeing737 | manilov.ap | CC BY 4.0 (conferido na página do Sketchfab em 2026-12-05) | https://sketchfab.com/3d-models/boeing737-259de41be0c7410e86b7e79be33d6b3a |
| Tráfego civil (A320) | Bulgaria Air Airbus A320-214 | Dave Love (Tyler_Dave) | CC BY 4.0 (conferido na página do Sketchfab em 2026-12-05) | https://sketchfab.com/3d-models/bulgaria-air-airbus-a320-214-ab1d295a30c1477eb8a81b072b5fbf06 |
| Tráfego civil (E-Jet) | KLM Cityhopper Embraer ERJ-175 | car66254 | CC BY 4.0 (conferido na página do Sketchfab em 2026-12-05) | https://sketchfab.com/3d-models/b9775b02756b4eadab7c01f680eab3e7 |
| Tráfego civil (787-9) | Boeing 787-9 | Nobilis 2 (nobilishornet2) | CC BY 4.0 (conferido na página do Sketchfab em 2026-12-05) | https://sketchfab.com/3d-models/boeing-787-9-b6711e2e698e4e469675c1154a50b7a3 |
| Foto cabine KC-390 | KC-390 cockpit.png | Fernando Xavier | CC BY-SA 4.0 (obras derivadas também em BY-SA) | https://commons.wikimedia.org/wiki/File:KC-390_cockpit.png |

## Modificações nos modelos (pintura, 2026-12-05)

As licenças CC BY exigem indicar que a obra foi alterada. Pinturas e insígnias são aproximações de jogo. Os arquivos originais estão em `Desktop/FSDS_originais_modelos`, fora do repositório.

| Modelo | Alteração |
|---|---|
| F-39E (ngkoret) | Cinza mais escuro; insígnias suecas trocadas pela estrela da FAB em baixa visibilidade. |
| Ala do F-39E (bohmerang) | Camuflagem sueca trocada por cinza FAB; insígnias trocadas; números da deriva removidos. A versão alterada continua sob CC BY-NC-SA 4.0. |
| A-29 (KOG_THORNS) | Textura azul-clara repintada com a camuflagem verde e cinza do próprio pacote; insígnias e inscrições da FAB. |
| KC-390 (KOG_THORNS) | Cinza escuro; estrela da FAB nas asas e na fuselagem. |
| P-8 (Muhamad Mirza Arrafi) | Branco trocado por cinza naval. |
| Mirage III (Spark_Customs) e A-4X (pandoraskitten) | Camuflagem verde e marrom com ventre azul-claro, roundels e deriva argentinos (cores por vértice; a malha foi subdividida). |
| Aviões comerciais do tráfego (os cinco acima) | Trem de pouso retirado em tempo de execução. No ERJ-175, o arquivo também perdeu as arestas do SketchUp (linhas) e a casca interna cinza. |

## Tráfego aéreo em tempo real

Posições ADS-B de [adsb.lol](https://adsb.lol) (dados sob ODbL 1.0), com [adsb.fi](https://adsb.fi) como reserva (uso pessoal e não comercial). O jogo consulta a região onde o avião está voando a cada 12 s.

# Raketsimulator — stap 4

Open `My project` in Unity Hub, open `Assets/Scenes/Main` en druk op Play. De standaardraket bestaat uit een capsule en twee trappen. De simulatie gebruikt meters, kilogrammen, seconden en newtons; de hemellichamen oefenen zwaartekracht uit op de raket en afgestoten trappen.

## Bediening

Klik eerst in het Game-venster. Met **I/K** verander je het gas, met **spatie** zet je de actieve motor aan of uit en met **Q/E** draai je de raket. Druk tijdens de vlucht op **X** om de onderste trap af te stoten. De motor van de volgende trap blijft uit totdat je die met spatie inschakelt. De delen krijgen een onderlinge scheidingssnelheid van 2 m/s; de impuls wordt verdeeld volgens hun massa. De afgestoten trap behoudt zijn kleur, vervolgt zelfstandig zijn baan en kan landen of crashen. Via de selectieknoppen kun je de raket of een afgestoten trap volgen.

**F** schakelt volgen; met het muiswiel of **+/-** zoom je en met **WASD**, pijltjes of slepen met de rechtermuisknop verschuif je de camera. De camera volgt aanvankelijk de raket en draait in de aardatmosfeer met de aarde mee. Bij openen volgt de kaart de raket, aangeduid met een wit pijltje. Schuif de kaart om het volgen te onderbreken; de zoom wordt onthouden. De tijdsregeling en herstartknop blijven beschikbaar. Tijdens gebruik van de motor is de tijdversnelling maximaal 3×.

De losse capsule is met Q/E te draaien, ook in de atmosfeer; de stuurstraaltjes zijn een vereenvoudigde rotatiebesturing zonder afzonderlijk brandstofverbruik. Richt het hitteschild aan de onderkant naar de aankomende lucht. Het scherm toont de schildhoek: bij maximaal 30 graden beschermt het schild zolang er schildcapaciteit over is. Staat het schild verder uit de richting, dan kan de capsule door verhitting verbranden. Na het openen van de parachute en na de landing kun je de capsule niet meer draaien. De parachute staat tegen de relatieve luchtstroming in. Afgestoten trappen krijgen op de kaart een eigen wit pijltje; klik erop om ze te volgen.

Het paneel toont voor elke gekoppelde trap de resterende brandstof, ideale delta-v en TWR bij maximale stuwkracht en de huidige lokale zwaartekracht. De berekening voor een hogere trap gaat ervan uit dat de lagere trappen al zijn afgeworpen; alle bovenliggende trappen en de capsule tellen mee. Cd en frontaal oppervlak van de trappen worden opgeslagen; luchtweerstand is voor de capsule en parachute vereenvoudigd gemodelleerd. Tijdens een snelle daling door de atmosfeer loopt de hittemeter op; bij 100% verbrandt de raket en stopt de motor. Afgestoten trappen kunnen zelfstandig verbranden. De losgekoppelde capsule heeft een hitteschild met beperkte capaciteit en wordt door de lucht afgeremd; het paneel toont de resterende schildcapaciteit. Het schild en de verhitting zijn vereenvoudigde spelregels, geen nauwkeurig temperatuur- of ablatiemodel, en een steile terugkeer kan alsnog tot een crash leiden. De losse capsule opent bij een daling onder 5 km en maximaal 200 m/s automatisch haar parachute; die remt af ten opzichte van de meedraaiende lucht. Bij een crash verschijnt een explosie.

## Eigen configuratie

Maak met **Assets > Create > Rocket Simulator > Rocket Engine** een motorasset. Maximale stuwkracht is per motor; stel ook Isp en het aantal motoren in. Maak daarna met **Assets > Create > Rocket Simulator > Rocket Stage** voor elke trap een trapasset en koppel de motorasset. Vul droge massa, brandstofmassa, Cd en frontaal oppervlak in.

Maak in de Hierarchy een leeg GameObject met **Simulation Manager** als component, stel de capsulemassa in en vul `Stage Configs` van onderste naar bovenste trap. Zonder toegewezen configuraties gebruikt de simulator de standaardraket. Sla de scene op. De bootstrap gebruikt de aanwezige manager.

## Tests

Open **Window > General > Test Runner > EditMode > Run All**. De tests controleren onder meer de bestaande zwaartekracht en besturing, verbruik met meerdere motoren, gedeeltelijke uitputting, ideale delta-v, massabehoud en een botsing van een afgeworpen trap. Voor contact worden zowel de basis als de neus van de actieve raket gecontroleerd; raakt de neus de grond, dan crasht de raket. Rook en vlamdeeltjes ontstaan bij de motor en bewegen daarna zelfstandig verder met hun beginsnelheid en een vereenvoudigde zwaartekracht. Bij een crash ontstaan vuur- en rookdeeltjes vanaf het berekende botsingspunt. De deeltjes botsen niet met het terrein. Er is geen botsing met de lanceertoren.

Bronnen voor GM: https://ssd.jpl.nasa.gov/astro_par.html; massa's, afstanden, afmetingen en rotatieperioden: https://nssdc.gsfc.nasa.gov/planetary/factsheet/ en https://nssdc.gsfc.nasa.gov/planetary/factsheet/ves.html. Beeldmateriaal: NASA/Goddard Space Flight Center Scientific Visualization Studio, Blue Marble https://svs.gsfc.nasa.gov/2915/, Clementine Moon Spin https://svs.gsfc.nasa.gov/3444/ en SDO/HMI https://svs.gsfc.nasa.gov/3897/.

De raketskin is met de ingebouwde afbeeldingsgenerator gemaakt voor dit project.

De vaste sterrenachtergrond is met de ingebouwde afbeeldingsgenerator gemaakt.

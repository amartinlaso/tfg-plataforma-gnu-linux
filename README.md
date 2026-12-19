# Laboratori GNU/Linux del TFG

Aquest treball de fi de grau (TFG) estudia com modernitzar el desplegament i l’operació d’aplicacions .NET Framework allotjades a IIS sobre Windows. Per avaluar una alternativa basada en contenidors GNU/Linux, s’ha desenvolupat una API de referència amb .NET 10 que gestiona un catàleg de productes bancaris amb dades fictícies.

## Com funciona el prototip

L’API i els serveis de suport s’executen en un únic node de Kubernetes (K3s). KrakenD dirigeix les peticions a la versió activa de l’API. SQL Server emmagatzema el catàleg i Redis permet evitar consultes repetides a la base de dades mitjançant una memòria cau. Quan algú sol·licita informació sobre un producte, l’API publica un missatge a RabbitMQ. Un consumidor integrat a la mateixa API el processa per simular la notificació.

Les pipelines d’Azure DevOps permeten provar una versió candidata abans d’activar-la (Blue/Green), recuperar la versió anterior i ajustar el nombre de rèpliques de l’API. Docker Compose gestiona l’agent que executa les pipelines i Nexus, que proporciona els paquets NuGet i les imatges de contenidor.

L’API envia registres, mètriques i traces a Elastic Agent mitjançant OpenTelemetry. L’agent també recull registres dels serveis de suport i envia les dades a Elasticsearch. Des de Kibana es pot seguir, per exemple, la traça d’una consulta al catàleg.

## Contingut del repositori

- [src/](src/) conté el codi de l’API i [exemples de peticions HTTP](src/Banking.Api/Banking.Api.http).
- [infra/](infra/) conté els fitxers de construcció de les imatges, les configuracions de Docker Compose i els manifests de Kubernetes.
- Els fitxers `azure-pipelines-*.yml` de l’arrel defineixen les [cinc pipelines del laboratori](docs/comandes-laboratori.md#operacions-a-azure-devops).

La solució [Tfg.Banking.slnx](Tfg.Banking.slnx) s’organitza en quatre projectes.

| Projecte | Responsabilitat |
| --- | --- |
| [Banking.Api](src/Banking.Api/) | Defineix les operacions HTTP, valida les peticions i configura la documentació OpenAPI i la telemetria. |
| [Banking.Application](src/Banking.Application/) | Implementa els casos d’ús del catàleg i les sol·licituds d’informació sobre productes. |
| [Banking.Domain](src/Banking.Domain/) | Defineix els productes bancaris i les regles de negoci que han de complir. |
| [Banking.Infrastructure](src/Banking.Infrastructure/) | Implementa l’accés a SQL Server, la memòria cau amb Redis i la publicació i el consum de missatges amb RabbitMQ. |

## Com compilar sense el laboratori

Per compilar la solució amb l’SDK de .NET indicat a [global.json](global.json) i accés a NuGet.org, executa aquestes ordres des de l’arrel del repositori:

```bash
dotnet restore Tfg.Banking.slnx --source https://api.nuget.org/v3/index.json
dotnet build Tfg.Banking.slnx -c Release --no-restore
```

L’opció `--source` s’aplica només a aquesta restauració. La compilació genera els binaris de l’API sense iniciar cap servei.

## Com reproduir el laboratori

El prototip està pensat per a un entorn acadèmic aïllat. Per reproduir el muntatge cal una màquina virtual amb Ubuntu Server, una xarxa privada amb sortida a Internet i un projecte propi d’Azure DevOps amb Azure Repos i Azure Pipelines. Al TFG es va utilitzar Hyper-V.

Al laboratori, la pipeline de l’API restaura els paquets a través del proxy NuGet de Nexus definit a [NuGet.Config](NuGet.Config).

- [Preparació i posada en marxa del laboratori](docs/preparacio-laboratori.md)
- [Comandes habituals del laboratori](docs/comandes-laboratori.md)

## Abast i limitacions

El laboratori s’ha validat amb una API de referència, dades fictícies i un clúster d’un sol node. Permet comprovar la integració dels components, el desplegament Blue/Green, la recuperació de versions, l’observabilitat i l’escalat horitzontal de l’API.

La configuració de seguretat s’ha simplificat per treballar dins d’una xarxa privada. L’alta disponibilitat davant la fallada d’un node i el rendiment amb càrregues representatives de producció queden fora de l’abast de les proves.

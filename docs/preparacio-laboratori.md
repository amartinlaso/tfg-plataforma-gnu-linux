# Preparació i posada en marxa del laboratori

Procediment per preparar el laboratori des d’una VM nova, desplegar el prototip i fer la primera consulta al catàleg bancari fictici. El muntatge del TFG es va fer per etapes. La guia recull la configuració consolidada en l’ordre necessari per instal·lar-la des de zero.

Nexus i l’agent d’Azure DevOps s’executen amb Docker Compose. L’API, els serveis de suport i la plataforma d’observabilitat s’executen en un únic node K3s.

El codi, els fitxers Compose, els manifests i els YAML de les pipelines han de correspondre a la mateixa revisió del projecte. Al TFG es va utilitzar Azure Repos com a origen de les pipelines. Per reproduir aquell flux, importa la revisió a un Azure Repos propi i selecciona-la des d’Azure Pipelines. Executa les ordres d’Ubuntu des de l’arrel del clon, excepte quan s’indiqui un altre directori.

Les adreces d’aquesta guia són les de la xarxa privada del laboratori. Si canvies la IP `172.28.60.10`, actualitza les referències a Compose, Nexus, les imatges i els manifests, `NuGet.Config`, els YAML de les pipelines i els enllaços dels quadres de Kibana. Actualitza també la variable `@baseUrl` de [src/Banking.Api/Banking.Api.http](../src/Banking.Api/Banking.Api.http).

Mantén els ports HTTP dins de la xarxa privada. Desa les credencials, els fitxers amb secrets i el kubeconfig de l’agent fora del control de versions.

## Índex

- [Adreces i ports del laboratori](#adreces-i-ports-del-laboratori)
- [Sistema amfitrió](#sistema-amfitrió)
- [1. Xarxa Hyper-V, màquina virtual Ubuntu i K3s](#1-xarxa-hyper-v-màquina-virtual-ubuntu-i-k3s)
- [2. Posada en servei de Nexus](#2-posada-en-servei-de-nexus)
- [3. Registre de l’agent i configuració d’Azure DevOps](#3-registre-de-lagent-i-configuració-dazure-devops)
- [4. Desplegament dels serveis de suport i d’observabilitat](#4-desplegament-dels-serveis-de-suport-i-dobservabilitat)
- [5. Publicació i activació de l’API amb Blue/Green](#5-publicació-i-activació-de-lapi-amb-bluegreen)
- [6. Primera consulta al catàleg i comprovació de la telemetria](#6-primera-consulta-al-catàleg-i-comprovació-de-la-telemetria)
- [Comandes habituals del laboratori](comandes-laboratori.md)

## Adreces i ports del laboratori

### Xarxa i accés a la VM

| Adreça | Ús |
| --- | --- |
| `172.28.60.0/24` | Subxarxa privada del commutador intern d’Hyper-V. |
| `172.28.60.1` | Interfície de Windows a la xarxa interna i passarel·la NAT de la VM. |
| `172.28.60.10` | IP fixa de la VM Ubuntu i del node K3s. SSH al port `22` i API Kubernetes al port `6443`. |
| `1.1.1.1` i `8.8.8.8` | Servidors DNS configurats a Ubuntu a l’exemple de la VM. |
| `127.0.0.1` | Connexions locals a la màquina on s’executa el client. Els túnels de diagnòstic de la guia de comandes escolten en aquesta adreça. |

### Serveis accessibles per l’amfitrió

| Adreça | Ús |
| --- | --- |
| `172.28.60.10:8081` | Web de Nexus, estat del servei i proxy NuGet. |
| `172.28.60.10:8082` | Registre on es publiquen les imatges de l’API. |
| `172.28.60.10:8083` | Registre intermediari per a les imatges base i les de tercers. |
| `172.28.60.10:30080` | KrakenD. Entrada al catàleg i a la informació del color actiu. |
| `172.28.60.10:30081` | Accés directe al color seleccionat per `api-preview`. |
| `172.28.60.10:30540` | Redis Insight, si es desplega. |
| `172.28.60.10:30561` | Kibana. |
| `172.28.60.10:30672` | RabbitMQ Management. |

### Serveis interns de K3s

Les aplicacions utilitzen els noms DNS dels serveis. Kubernetes assigna les IP dels serveis i dels pods. Consulta les ordres per llistar-les a [K3s i dependències](comandes-laboratori.md#k3s-i-dependències). En la configuració documentada, `10.43.0.1:443` correspon al servei intern de l’API Kubernetes i `10.43.0.10` a CoreDNS.

| Nom i port interns | Ús |
| --- | --- |
| `api-active.tfg-app.svc.cluster.local:8080` | Backend del color actiu que consulta KrakenD. |
| `sqlserver.tfg-data.svc.cluster.local:1433` | Base de dades del catàleg. |
| `redis.tfg-data.svc.cluster.local:6379` | Memòria cau del catàleg. |
| `rabbitmq.tfg-data.svc.cluster.local:5672` | Missatgeria AMQP al vhost `tfg`. |
| `elastic-agent.tfg-observability.svc.cluster.local:4318` | Recepció de logs, mètriques i traces de l’API per OTLP/HTTP. |
| `elasticsearch.tfg-observability.svc.cluster.local:9200` | Emmagatzematge de telemetria on l’Elastic Agent envia les dades i que consulta Kibana. |

El port `13133` del pod d’Elastic Agent és per a les sondes de Kubernetes.

### Ports temporals de comprovació i diagnòstic

| Adreça | Ús |
| --- | --- |
| `172.28.60.10:<port assignat per Docker>` | La pipeline publica temporalment el port `8080` del contenidor de prova a la IP de la VM i obté el port assignat amb `docker port`. Per exemple, `32776` pot aparèixer en una execució. La pipeline hi comprova `/health/live` i `/version` i elimina el contenidor en acabar. |
| `127.0.0.1:14330` | [Túnel de diagnòstic](comandes-laboratori.md#k3s-i-dependències) al Service intern de SQL Server al port `1433`. |
| `127.0.0.1:18080` | [Túnel de diagnòstic](comandes-laboratori.md#krakend-api-activa-i-candidata) al port `8080` del pod de l’API seleccionat. |

## Sistema amfitrió

Els passos 1 i 2 de l’apartat següent són específics de Windows amb Hyper-V i PowerShell. L’exemple de connexió del pas 4 també utilitza la sintaxi de PowerShell.

Si treballes des d’un altre sistema amfitrió, crea una VM compatible amb Ubuntu Server amd64 amb l’hipervisor que tinguis disponible. La VM necessita una adreça estable en una xarxa privada, sortida a Internet i accés des de l’amfitrió per SSH i pels ports del laboratori. Un cop preparada la VM i la xarxa, continua pel pas 3. Per connectar-t’hi, fes servir el client SSH i la ruta de clau del teu sistema.

La resta d’ordres de terminal s’executen dins d’Ubuntu. Les interfícies web es poden obrir des del navegador de l’amfitrió, i les pipelines es configuren a Azure DevOps. La configuració de referència del TFG es va fer sobre Hyper-V.

## 1. Xarxa Hyper-V, màquina virtual Ubuntu i K3s

### Màquina virtual i accés remot

1. Activa Hyper-V a Windows i reinicia si cal. En una sessió PowerShell d’administrador, revisa els commutadors, les NAT i les rutes existents amb `Get-VMSwitch`, `Get-NetNat` i `Get-NetRoute -AddressFamily IPv4`. Si el rang és lliure i el commutador i la NAT encara no existeixen, crea’ls:

   ```powershell
   New-VMSwitch -Name 'TFG-Interna' -SwitchType Internal
   New-NetIPAddress -InterfaceAlias 'vEthernet (TFG-Interna)' -IPAddress 172.28.60.1 -PrefixLength 24
   New-NetNat -Name 'TFG-NAT' -InternalIPInterfaceAddressPrefix '172.28.60.0/24'
   ```

2. Des de l’Administrador d’Hyper-V, crea la VM `tfg-lab` de generació 2, connectada a `TFG-Interna`, amb Secure Boot i la plantilla **Microsoft UEFI Certificate Authority**. La configuració de referència del laboratori és de 8 vCPU, 14 GiB de memòria assignada i un VHDX dinàmic de 200 GiB. Comprova l’espai disponible a Windows abans de crear el disc.
3. Munta la ISO d’Ubuntu Server amd64 i instal·la el sistema amb OpenSSH Server, el nom `tfg-lab` i l’usuari `tfgadmin`. Al laboratori es va utilitzar un disc ext4 sense LVM. L’entorn documentat utilitza Ubuntu Server 26.04.1 LTS. Configura la interfície amb l’adreça estàtica `172.28.60.10/24`, passarel·la `172.28.60.1` i DNS `1.1.1.1` i `8.8.8.8`. La NAT de l’exemple requereix configurar la IP a Ubuntu. En acabar, retira la ISO i comprova la sortida a Internet des de la VM.
4. Genera una clau Ed25519 a Windows i afegeix la clau pública a `~/.ssh/authorized_keys` de l’usuari d’Ubuntu. A la primera connexió, compara l’empremta amb la que mostra `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` a la consola de la VM. Utilitza `ssh -i "$env:USERPROFILE\.ssh\tfg-lab" tfgadmin@172.28.60.10` des de PowerShell si has desat la clau amb aquest nom. El desenvolupament del TFG es va fer amb VS Code i Remote SSH, obrint el clon dins d’Ubuntu.

### Eines de la VM

Instal·la Git, les eines bàsiques i el SDK de .NET 10 a Ubuntu:

```bash
sudo apt update
sudo apt install ca-certificates chrony curl git jq less openssl unzip dotnet-sdk-10.0
dotnet --list-sdks
```

La revisió documentada declara l’SDK `10.0.115` a `global.json` i al Dockerfile de l’agent. Per accedir al teu Azure Repos per SSH, configura una clau pròpia a Ubuntu i registra la pública al perfil d’Azure DevOps. Quan hagis importat la revisió al teu projecte, copia l’URL SSH de **Repos → Clone** i clona’l amb l’usuari d’Ubuntu:

```bash
read -r -p 'URL SSH del repositori Azure Repos: ' TFG_REPO_URL
mkdir -p ~/tfg
git clone "$TFG_REPO_URL" ~/tfg/plataforma
cd ~/tfg/plataforma
dotnet --version
```

Si la versió d’apt és incompatible amb el `global.json` del clon, instal·la l’SDK que hi consta abans de continuar. Per a la revisió documentada, pots fer la mateixa instal·lació de l’SDK que el Dockerfile de l’agent, al directori particular de l’usuari:

```bash
curl -fL https://dot.net/v1/dotnet-install.sh -o ~/tfg/dotnet-install.sh
bash ~/tfg/dotnet-install.sh --version 10.0.115 --architecture x64 --install-dir "$HOME/.dotnet" --no-path
export PATH="$HOME/.dotnet:$PATH"
dotnet --version
```

Per conservar aquest `PATH` en noves sessions SSH, afegeix l’ordre `export` a `~/.profile`.

Afegeix el repositori apt de Docker per a la versió real d’Ubuntu i instal·la Docker Engine, Compose i Buildx:

```bash
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
. /etc/os-release
printf 'deb [arch=amd64 signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu %s stable\n' "$VERSION_CODENAME" |
  sudo tee /etc/apt/sources.list.d/docker.list
sudo apt update
sudo apt install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo systemctl enable --now docker
sudo docker run --rm hello-world
sudo docker compose version
sudo docker buildx version
```

Si Docker ja té una font apt configurada, conserva una sola entrada per al repositori. L’inventari inicial documenta Docker Engine `29.9.2`, Compose `5.6.1` i Buildx `0.38.1`. Les ordres apt seleccionen els candidats disponibles el dia de la instal·lació.

### Configuració de K3s

Desactiva la swap amb `sudo swapoff -a` i comenta l’entrada corresponent a `/etc/fstab` si existeix. Crea `/etc/rancher/k3s` i desa el fitxer següent a `/etc/rancher/k3s/config.yaml`:

```yaml
node-name: tfg-lab
node-ip: 172.28.60.10
advertise-address: 172.28.60.10
tls-san:
  - tfg-lab.tfg.test
  - 172.28.60.10
write-kubeconfig-mode: "0600"
secrets-encryption: true
disable:
  - traefik
  - servicelb
kube-proxy-arg:
  - "nodeport-addresses=172.28.60.10/32"
```

Descarrega l’instal·lador i revisa’l abans d’executar-lo amb la versió documentada del clúster:

```bash
mkdir -p ~/tfg/instaladores
curl -fL https://get.k3s.io -o ~/tfg/instaladores/install-k3s.sh
less ~/tfg/instaladores/install-k3s.sh
sudo env INSTALL_K3S_VERSION='v1.36.5+k3s1' sh ~/tfg/instaladores/install-k3s.sh
sudo k3s kubectl get nodes -o wide
sudo k3s kubectl get pods -A
sudo k3s kubectl get storageclass local-path
```

Espera que el node estigui `Ready` i que hi hagi la classe `local-path` per als volums. A partir d’aquí, executa les ordres d’operador amb `sudo k3s kubectl`.

## 2. Posada en servei de Nexus

### Dades i registres

El Compose `infra/nexus/compose.yaml` declara Nexus `3.98.0` i munta `/srv/tfg/nexus-data`. Aquest directori conserva la configuració del servei, els artefactes i els logs que recull Elastic Agent. Prepara el directori en una instal·lació nova:

```bash
sudo docker compose -f infra/nexus/compose.yaml pull
sudo docker run --rm --platform linux/amd64 --entrypoint id sonatype/nexus3:3.98.0
sudo install -d -o 200 -g 200 -m 0750 /srv/tfg/nexus-data
sudo docker compose -f infra/nexus/compose.yaml up -d nexus
curl -fsS http://172.28.60.10:8081/service/rest/v1/status
```

L’ordre `install` pressuposa que la comprovació de la imatge retorna UID i GID 200 i que el directori encara no conté dades. Espera que Nexus estigui disponible i obre `http://172.28.60.10:8081`. La contrasenya inicial es troba a `/srv/tfg/nexus-data/admin.password`. Consulta-la privadament i canvia-la a l’assistent de Nexus.

A **Security → Realms**, activa **Docker Bearer Token Realm**. Crea els repositoris amb el blob store persistent `default`:

| Repositori | Tipus i configuració |
| --- | --- |
| `tfg-images` | Docker hosted amb connector HTTP **8082** i **Disable redeploy**. La pipeline hi publica imatges amb el nom `tfg-api`. |
| `nuget.org-proxy` | Proxy NuGet V3 a `https://api.nuget.org/v3/index.json`. S’accedeix a través del port **8081**. |
| `dockerhub-proxy` | Proxy Docker a `https://registry-1.docker.io`, amb **Use Docker Hub**. |
| `mcr-proxy` | Proxy Docker a `https://mcr.microsoft.com`, amb **Use proxy registry**. |
| `elastic-proxy` | Proxy Docker a `https://docker.elastic.co`, amb **Use proxy registry**. |
| `docker-public` | Grup Docker al connector HTTP **8083**. Afegeix `dockerhub-proxy`, `mcr-proxy` i `elastic-proxy` en aquest ordre. |

Permet lectura anònima als repositoris que utilitzen Docker, K3s i NuGet. Als connectors Docker, habilita l’opció equivalent a **anonymous pull**. Crea el compte de publicació de l’API amb els privilegis `browse`, `read`, `add` i `edit` de `tfg-images`. Reserva l’escriptura al compte de publicació i conserva el bloqueig de sobreescriptura d’etiquetes.

### Accés des de Docker i K3s

Fusiona el fragment següent amb la configuració existent de Docker a `/etc/docker/daemon.json`. El port 8082 serveix per publicar l’API i el 8083 serveix, entre altres usos, per descarregar la imatge base quan es construeix l’API:

```json
{
  "log-driver": "json-file",
  "log-opts": { "max-size": "10m", "max-file": "3" },
  "insecure-registries": ["172.28.60.10:8082", "172.28.60.10:8083"]
}
```

Afegeix aquests endpoints a `/etc/rancher/k3s/registries.yaml`, conservant els que hi pugui haver:

```yaml
mirrors:
  "172.28.60.10:8082":
    endpoint: ["http://172.28.60.10:8082"]
  "172.28.60.10:8083":
    endpoint: ["http://172.28.60.10:8083"]
```

Amb les pipelines aturades, valida el JSON de Docker, atura Nexus ordenadament i aplica el canvi. Torna a iniciar Nexus i espera que respongui abans de reiniciar K3s:

```bash
sudo dockerd --validate --config-file=/etc/docker/daemon.json
sudo docker compose -f infra/nexus/compose.yaml stop nexus
sudo systemctl restart docker
sudo docker compose -f infra/nexus/compose.yaml up -d nexus
curl -fsS http://172.28.60.10:8081/service/rest/v1/status
```

```bash
sudo systemctl restart k3s
sudo k3s kubectl get nodes
curl -i http://172.28.60.10:8082/v2/
curl -i http://172.28.60.10:8083/v2/
curl -fsS http://172.28.60.10:8081/repository/nuget.org-proxy/index.json
```

Un HTTP 401 amb capçalera `WWW-Authenticate: Bearer` indica que el connector respon al repte del registre. La descàrrega efectiva es comprova en recuperar la imatge base des de Docker i en desplegar els pods; la publicació es comprova amb la pipeline de l’API.

`NuGet.Config` apunta al proxy NuGet de Nexus. Pots restaurar els paquets de l’API amb `dotnet restore src/Banking.Api/Banking.Api.csproj --configfile NuGet.Config`.

## 3. Registre de l’agent i configuració d’Azure DevOps

| Fitxer a `infra/agent/` | Quan s’utilitza |
| --- | --- |
| `.env.example` | Durant la configuració inicial, es copia a `.env` i s’hi indiquen l’organització d’Azure DevOps, l’UID de l’usuari d’Ubuntu i el GID del socket Docker. |
| `compose.yaml` | Docker Compose el llegeix quan es construeix, s’inicia o es recrea el contenidor. Hi configura els muntatges i el volum de treball. |
| `dockerfile` | Docker el fa servir per construir la imatge amb `docker compose up -d --build agent`. Instal·la l’agent i les eines de les pipelines. |
| `start.sh` | Docker l’executa quan arrenca el contenidor. El script registra o reutilitza l’agent, l’executa i intenta desregistrar-lo en acabar. |

Crea el pool autoallotjat `TFG-Linux`. El Compose defineix l’agent `tfg-linux-01` i la imatge de construcció declara la versió `5.282.0`. Copia `infra/agent/.env.example` a `infra/agent/.env`, si encara no existeix, i posa l’adreça de la teva organització a `AZP_URL`. Revisa les rutes dels fitxers muntats a `infra/agent/compose.yaml` si has canviat el nom de l’usuari Ubuntu.

Crea un PAT de registre amb **Agent Pools (Read & manage)**. Prepara el directori privat amb `install -d -m 0700 ~/.config/tfg/secrets`, desa el PAT a `~/.config/tfg/secrets/azp-token` amb un editor i aplica `chmod 600 ~/.config/tfg/secrets/azp-token`. Executa `id -u` i `stat -c '%g' /var/run/docker.sock` com a usuari d’Ubuntu. Desa els dos valors a `infra/agent/.env` amb els noms `TFG_AGENT_UID` i `TFG_DOCKER_GID` respectivament.

### Identitat de Kubernetes

Des de l’arrel del clon, l’operador aplica `infra/k8s/agent-rbac.yaml` per crear `tfg-app` i els permisos de la identitat `tfg-api-deployer`. En una instal·lació nova, crea una clau de client i una sol·licitud de certificat per al mateix nom:

```bash
TFG_REPO_ROOT="$PWD"
sudo k3s kubectl apply -f infra/k8s/agent-rbac.yaml
install -d -m 0700 ~/.config/tfg/secrets/k3s-agent
cd ~/.config/tfg/secrets/k3s-agent
umask 077
openssl genrsa -out client.key 3072
openssl req -new -key client.key -out client.csr -subj '/CN=tfg-api-deployer'
TFG_AGENT_CSR=$(base64 -w0 client.csr)
sudo k3s kubectl apply -f - <<YAML
apiVersion: certificates.k8s.io/v1
kind: CertificateSigningRequest
metadata:
  name: tfg-api-deployer-inicial
spec:
  request: $TFG_AGENT_CSR
  signerName: kubernetes.io/kube-apiserver-client
  expirationSeconds: 7776000
  usages:
    - client auth
YAML
sudo k3s kubectl certificate approve tfg-api-deployer-inicial
sudo k3s kubectl get csr tfg-api-deployer-inicial -o jsonpath='{.status.certificate}' | base64 -d > client.crt
openssl x509 -in client.crt -noout -subject -dates
sudo cat /var/lib/rancher/k3s/server/tls/server-ca.crt > ca.crt
```

Continua quan el certificat es pugui llegir i el subjecte sigui `tfg-api-deployer`. Crea el kubeconfig que muntarà el Compose:

```bash
sudo k3s kubectl --kubeconfig="$PWD/kubeconfig" config set-cluster tfg-lab --server=https://172.28.60.10:6443 --certificate-authority="$PWD/ca.crt" --embed-certs=true
sudo k3s kubectl --kubeconfig="$PWD/kubeconfig" config set-credentials tfg-api-deployer --client-certificate="$PWD/client.crt" --client-key="$PWD/client.key" --embed-certs=true
sudo k3s kubectl --kubeconfig="$PWD/kubeconfig" config set-context tfg-agent --cluster=tfg-lab --user=tfg-api-deployer --namespace=tfg-app
sudo k3s kubectl --kubeconfig="$PWD/kubeconfig" config use-context tfg-agent
sudo chown "$(id -u):$(id -g)" kubeconfig
chmod 600 client.key kubeconfig
cd "$TFG_REPO_ROOT"
```

El Compose munta en lectura aquest kubeconfig i el PAT. Conserva la identitat de l’agent separada de les credencials d’administració.

Des de l’arrel del clon, obre el directori `infra/agent` per utilitzar el seu fitxer `.env`. Valida el Compose i inicia l’agent:

```bash
cd infra/agent
sudo docker compose config --quiet
sudo docker compose up -d --build agent
sudo docker compose logs --tail=60 agent
cd ../..
```

Comprova que apareix **Online** al pool i que el log mostra `Listening for Jobs`. A Azure Pipelines, crea la pipeline que apunta a `azure-pipelines-entorn.yml`, autoritza-la al pool i executa-la manualment. Comprova al resultat el checkout, les versions de les eines i que les dues consultes d’autorització de Kubernetes retornen `yes`.

Els fitxers Compose de Nexus i de l’agent tenen la política `restart: unless-stopped`. Amb Docker habilitat a l’arrencada, quan reprenguis el laboratori comprova que Nexus respon i que l’agent torna a aparèixer **Online** abans de llançar pipelines. El directori de dades de Nexus i el volum de treball de l’agent són persistents.

### Configuració comuna de les pipelines

A **Pipelines → Environments**, crea `tfg-api-lab` de tipus **None**. Afegeix **Exclusive lock** a **Approvals and checks**. Les pipelines de desplegament utilitzen aquest recurs per coordinar-se. La validació manual de l’API es fa dins de la pipeline després de comprovar la candidata. Autoritza les pipelines al pool, a l’Environment i als grups de variables de **Library** segons el seu ús.

## 4. Desplegament dels serveis de suport i d’observabilitat

Els fitxers d’`infra/k8s/` s’utilitzen en aquests moments del desplegament:

| Fitxers | Quan s’utilitzen |
| --- | --- |
| Espais de noms i permisos RBAC | L’operador els aplica durant la preparació inicial, abans d’executar les pipelines de desplegament. |
| Manifests dels components | La pipeline de components aplica les carpetes seleccionades. Per a l’observabilitat, valida el conjunt i desplega Elasticsearch, Kibana i Elastic Agent en aquest ordre. |
| `api/kustomization.yaml` | L’operador el fa servir una vegada per crear els recursos inicials dels dos colors. Les pipelines gestionen els desplegaments posteriors. |
| `api/active-replicas.json` | Les pipelines el llegeixen per determinar quantes rèpliques ha de tenir el color actiu. |

Com a operador, prepara els namespaces i els permisos declarats al repositori:

```bash
sudo k3s kubectl apply -f infra/k8s/namespace-tfg-data.yaml
sudo k3s kubectl apply -f infra/k8s/observability/namespace.yaml
sudo k3s kubectl apply -f infra/k8s/krakend/rbac.yaml
sudo k3s kubectl apply -f infra/k8s/components-rbac.yaml
free -h
df -h /
sysctl vm.max_map_count
```

El laboratori documenta `vm.max_map_count=1048576` per a Elasticsearch. Si el valor de la VM és inferior, desa `vm.max_map_count=1048576` a `/etc/sysctl.d/99-tfg-elasticsearch.conf` i aplica’l amb `sudo sysctl --load=/etc/sysctl.d/99-tfg-elasticsearch.conf`. Els manifests del laboratori contenen les excepcions d’AppArmor dels contenidors SQL Server i Elasticsearch.

El PVC d’Elasticsearch conserva la telemetria indexada i els objectes desats de Kibana. El d’Elastic Agent conserva les posicions de lectura dels fitxers de log. El fitxer `kibana-dashboards.ndjson` permet importar les definicions dels quadres de comandament i les vistes en una altra instal·lació.

Abans de desplegar l’observabilitat, comprova que existeix `/srv/tfg/nexus-data/log`. Elastic Agent munta aquest directori per llegir els logs de Nexus. Si has canviat el directori de dades de Nexus, ajusta la ruta `hostPath` del volum `nexus-logs` a `infra/k8s/observability/elastic-agent/daemonset.yaml`.

A **Library**, crea el grup `tfg-components-lab` i marca com a secretes les quatre variables següents:

| Variable | Secret de Kubernetes que actualitza la pipeline |
| --- | --- |
| `MSSQL_SA_PASSWORD` | `sqlserver-credentials` |
| `RABBITMQ_DEFAULT_USER` | `rabbitmq-credentials` |
| `RABBITMQ_DEFAULT_PASS` | `rabbitmq-credentials` |
| `RABBITMQ_ERLANG_COOKIE` | `rabbitmq-credentials` |

Per a la instal·lació nova, crea els dos Secrets buits abans de la primera execució. La pipeline escriurà els valors de Library:

```bash
sudo k3s kubectl create secret generic sqlserver-credentials -n tfg-data
sudo k3s kubectl create secret generic rabbitmq-credentials -n tfg-data
```

Crea i executa manualment la pipeline `azure-pipelines-components.yml`. Selecciona `sqlserver`, `redis`, `rabbitmq`, `observability` i `krakend`. Al TFG també es va fer servir Redis Insight per consultar les claus de la cau. Selecciona `redisinsight` si vols reproduir aquesta part. L’execució valida els manifests al servidor, els aplica i espera la disponibilitat de cada grup. Mantén els volums i les credencials existents si repeteixes un desplegament.

```bash
sudo k3s kubectl get pods,svc,pvc -A
sudo k3s kubectl -n tfg-data exec deployment/redis -- redis-cli -e PING
sudo k3s kubectl -n tfg-data exec rabbitmq-0 -- rabbitmq-diagnostics -q check_running
curl -fsS http://172.28.60.10:30561/api/status
```

Espera que els pods estiguin preparats, que els volums en ús estiguin `Bound` i que Redis retorni `PONG`. El catàleg estarà disponible a través de KrakenD quan s’activi la primera versió de l’API.

La pipeline de components llegeix els fitxers d’Azure Repos. Si edites la configuració al clon local, fes un `commit` i un `push` dels canvis a Azure Repos abans de tornar a executar la pipeline. A Azure Pipelines, selecciona la branca que conté els canvis.

Per canviar les rutes del gateway, edita `infra/k8s/krakend/krakend.json` i torna a executar la pipeline de components amb `krakend` seleccionat. Kustomize genera el ConfigMap a partir del JSON i el Deployment el munta a `/etc/krakend/krakend.json`. Si el contingut canvia, el nom del ConfigMap també canvia i Kubernetes actualitza el pod.

Per canviar la configuració de Redis, edita `infra/k8s/redis/redis.conf` i torna a executar la pipeline de components amb `redis` seleccionat. Si el canvi recrea el pod, la cau arrenca buida i es torna a omplir amb les consultes posteriors.

Des del navegador de l’amfitrió es pot obrir **RabbitMQ Management** a `http://172.28.60.10:30672`. Entra amb el compte configurat i selecciona el vhost `tfg`.

El PVC de RabbitMQ conserva les cues, els usuaris i el vhost. Si el reutilitzes, conserva la cookie d’Erlang i les credencials que corresponen al broker. Canviar `RABBITMQ_DEFAULT_USER` o `RABBITMQ_DEFAULT_PASS` a Library no modifica les credencials d’un broker ja inicialitzat.

Si has desplegat **Redis Insight**, obre `http://172.28.60.10:30540` i revisa les condicions d’ús que mostra la interfície en el primer accés. Comprova si hi apareix la connexió `TFG Redis` preconfigurada al Deployment. Si no hi és, afegeix-la manualment amb `redis.tfg-data.svc.cluster.local:6379`, sense contrasenya ni TLS. Aquesta adreça es resol des del pod de Redis Insight.

### Compte SQL del catàleg

Obrir una sessió amb `sqlcmd` comprova que el motor accepta la connexió i autentica el compte `sa`. Si reutilitzes el PVC, canviar el Secret no modifica la contrasenya `sa` ja desada a SQL Server. La consulta del catàleg es comprova després, des de l’API.

Obre una sessió privada de `sqlcmd` amb el compte d’administració del contenidor:

```bash
sudo k3s kubectl exec -it -n tfg-data statefulset/sqlserver -- \
  sh -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -No -b'
```

En una base nova, crea el login de l’API amb una contrasenya pròpia. Substitueix el marcador abans d’executar el lot:

```sql
USE [master];
CREATE LOGIN [banking_app] WITH PASSWORD = 'SUBSTITUEIX_PER_UN_SECRET', CHECK_POLICY = ON;
GRANT CREATE ANY DATABASE TO [banking_app];
GO
EXIT
```

L’API crea `TfgBanking`, l’esquema i les dades inicials quan arrenca sobre una instal·lació nova. Si la base ja existeix, conserva-la i prepara el compte d’acord amb el perfil del laboratori, amb usuari associat a `banking_app` i rol `db_owner` dins de `TfgBanking`. Mantén la recreació de la base desactivada durant Blue/Green.

## 5. Publicació i activació de l’API amb Blue/Green

La pipeline publica l’API amb `dotnet publish` i utilitza el directori resultant com a context de construcció del fitxer `infra/api/dockerfile`. La imatge incorpora els fitxers publicats i s’executa sobre la imatge base d’ASP.NET obtinguda a través de Nexus.

A **Library**, crea el grup `tfg-api-lab` amb aquestes variables:

| Variable | Valor del laboratori |
| --- | --- |
| `Database__Enabled` | `true` |
| `Database__RecreateOnStartup` | `false` |
| `ConnectionStrings__Banking` | Cadena secreta amb el compte SQL de l’API. Plantilla a sota. |
| `Redis__Enabled` | `true` |
| `Redis__ConnectionString` | `redis.tfg-data.svc.cluster.local:6379` |
| `RabbitMq__Enabled` | `true` |
| `RabbitMq__Uri` | URI secreta AMQP amb l’usuari i la contrasenya de RabbitMQ i el vhost `tfg`. |
| `ElasticAgent__Uri` | `http://elastic-agent.tfg-observability.svc.cluster.local:4318` |

Plantilles per a les dues connexions privades. Substitueix els marcadors i codifica els caràcters reservats de l’usuari i la contrasenya a la URI:

```text
Server=sqlserver.tfg-data.svc.cluster.local,1433;Database=TfgBanking;User ID=banking_app;Password=SUBSTITUEIX;Encrypt=False;Connect Timeout=2;ConnectRetryCount=0
amqp://USUARI:CONTRASENYA@rabbitmq.tfg-data.svc.cluster.local:5672/tfg
```

Crea els Secrets inicials dels dos colors. Si els Deployments i els Services de l’API encara no existeixen, valida els manifests i crea’ls:

```bash
sudo k3s kubectl create secret generic api-blue-settings -n tfg-app
sudo k3s kubectl create secret generic api-green-settings -n tfg-app
sudo k3s kubectl create --dry-run=server -k infra/k8s/api
sudo k3s kubectl create -k infra/k8s/api
```

Els Deployments comencen amb zero rèpliques. L’etiqueta inicial dels manifests no s’ha d’importar al Nexus nou: la pipeline assigna la imatge que acaba de publicar abans d’arrencar la candidata. Reserva aquesta creació a la primera instal·lació; les actualitzacions posteriors les gestiona la pipeline.

Crea la pipeline `azure-pipelines-api.yml` i autoritza-la a l’Environment i al grup de variables. A l’editor de la pipeline, obre **Variables** i crea aquestes dues entrades per publicar imatges a Nexus:

| Variable | Valor | Secreta |
| --- | --- | --- |
| `NEXUS_USERNAME` | Usuari del compte amb permís de publicació a `tfg-images`. | No |
| `NEXUS_PASSWORD` | Contrasenya del mateix compte. | Sí |

A Azure Repos, dona a la identitat de la compilació accés al repositori i permís de creació d’etiquetes Git. La pipeline publica l’etiqueta al repositori amb el token del job.

Executa la pipeline sobre la branca i revisió que vols desplegar amb `versionNexus=none`. El flux restaura els paquets via Nexus, compila l’API, comprova la salut i la versió en un contenidor temporal accessible per un [port assignat per Docker](#ports-temporals-de-comprovació-i-diagnòstic) i publica la imatge amb l’etiqueta `0.1.<BuildId>`. Després actualitza el Secret del color candidat, hi desplega la imatge i comprova que respon per `api-preview`.

Durant la pausa d’aprovació, comprova la candidata al port **30081**:

```bash
curl -fsS http://172.28.60.10:30081/health/ready
curl -fsS http://172.28.60.10:30081/version
```

També pots obrir [Scalar](http://172.28.60.10:30081/scalar/v1) a través d’`api-preview` per consultar les operacions de la candidata, els paràmetres i les respostes previstes.

A Azure DevOps, aprova la validació manual si la versió coincideix amb l’esperada. La pipeline desactiva el consumidor RabbitMQ del color sortint, si n’hi ha. Després actualitza el selector d’`api-active` perquè KrakenD dirigeixi les peticions al color aprovat. Finalment activa el consumidor del mateix color i hi aplica el recompte declarat a `infra/k8s/api/active-replicas.json`. Durant la validació, `api-preview` apunta al color candidat. Un cop activat el candidat, la pipeline torna a apuntar `api-preview` al color que queda en espera. Després del primer desplegament, aquest color pot quedar sense pods preparats. Comprova la versió activa a través de KrakenD.

Els desplegaments de l’API utilitzen l’estratègia `Recreate`. El canvi de configuració del consumidor de RabbitMQ implica recrear els pods i pot provocar una interrupció temporal del servei HTTP.

Quan canvia el color actiu, la pipeline actualitza el selector del servei `api-active` i l’anotació `tfg/activation` amb el color i la versió actius. El camp `previous` desa la versió, la imatge i la revisió de configuració del desplegament anterior. La pipeline de retorn dedueix el color anterior a partir de l’actiu i contrasta aquestes dades amb el desplegament en espera. En la primera activació i després d’un retorn, `previous` queda a `null`.

Quan es prepara una nova candidata, se substitueix la versió del color en espera i es perd la possibilitat de tornar-hi directament. Si es rebutja la candidata, la versió activa continua en servei. Per recuperar la versió substituïda, cal tornar a desplegar la imatge conservada a Nexus amb el paràmetre `versionNexus`.

## 6. Primera consulta al catàleg i comprovació de la telemetria

```bash
sudo k3s kubectl get pods,svc,pvc -A
sudo k3s kubectl get service api-active -n tfg-app -o jsonpath='{.spec.selector.color}'
curl -fsS http://172.28.60.10:30080/version
curl -fsS http://172.28.60.10:30080/health/ready
curl -ifsS http://172.28.60.10:30080/api/products
```

A la resposta de `/version` a través de KrakenD, comprova que `version` coincideix amb la versió de l’API que has activat i que `selectedColor` coincideix amb el color del selector d’`api-active`. La consulta del catàleg ha de retornar HTTP 200 i el llistat de productes en JSON.

Des de VS Code amb httpYac es poden repetir les peticions del fitxer `src/Banking.Api/Banking.Api.http`. Per a peticions sobre un producte individual, usa un identificador retornat pel catàleg del teu desplegament.

Per comprovar RabbitMQ, executa la petició **Sol·licitar informació** del mateix fitxer amb un identificador del catàleg. Comprova que retorna HTTP 202 i copia el `messageId` de la resposta. El codi 202 confirma la publicació al broker. Per comprovar el consum, consulta els logs dels pods del color actiu i cerca una línia amb el mateix identificador i el text `ACK sent`.

```bash
COLOR_ACTIU=$(sudo k3s kubectl -n tfg-app get service api-active -o jsonpath='{.spec.selector.color}')
read -r -p 'messageId de la resposta: ' MESSAGE_ID
sudo k3s kubectl -n tfg-app logs -l "app=banking-api,color=$COLOR_ACTIU" --since=5m --tail=-1 |
  grep -F -- "$MESSAGE_ID" | grep -F 'ACK sent'
```

Obre Kibana a `http://172.28.60.10:30561`, selecciona el període de la consulta i busca la transacció al servei `tfg-banking-api` a APM. Per reproduir els quadres del TFG, importa `infra/k8s/observability/kibana/dashboards/kibana-dashboards.ndjson` a **Saved Objects → Import** i comprova que pots obrir el detall de l’API i la traça generada. L’export conté les definicions dels quadres. Genera peticions noves per alimentar les vistes de la teva instal·lació.

Si un pod queda en `ImagePullBackOff`, consulta’n els esdeveniments amb `sudo k3s kubectl describe pod` i revisa el registre Nexus corresponent. Si el catàleg respon i no apareix la traça, comprova el període, la sincronització del rellotge de la VM, `ElasticAgent__Uri` i els errors d’ingesta:

```bash
timedatectl status
chronyc tracking
sudo k3s kubectl logs -n tfg-observability daemonset/elastic-agent --tail=100
```

Al laboratori es va detectar un desfasament real del rellotge de la VM que afectava l’hora de les traces. Si es repeteix, comprova les fonts amb `chronyc sources -n`. Amb fonts NTP concordants i el desfasament confirmat, aplica la correcció amb `sudo chronyc makestep` fora d’una prova en curs i genera una petició nova. Si només varia l’hora de presentació, revisa la zona horària de Kibana.

Per consultar les ordres d’ús diari, el diagnòstic dels components i les operacions d’Azure DevOps, obre [Comandes habituals del laboratori](comandes-laboratori.md).

Les comprovacions d’aquesta guia indiquen què cal observar en reproduir el muntatge. Els resultats obtinguts durant el TFG es documenten al capítol 8 de la memòria i les evidències es recullen a l’Annex D.

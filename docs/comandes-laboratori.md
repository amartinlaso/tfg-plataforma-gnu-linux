# Comandes habituals del laboratori

Per preparar una instal·lació nova, segueix la [guia de preparació i posada en marxa](preparacio-laboratori.md). Executa les comandes Bash a la VM Ubuntu des de l’arrel del clon, llevat dels exemples SSH. Les comandes utilitzen les adreces de l’[inventari de xarxa](preparacio-laboratori.md#adreces-i-ports-del-laboratori).

## Accés i compilació

Des de Windows amb PowerShell, connecta’t amb la clau del laboratori:

```powershell
ssh -i "$env:USERPROFILE\.ssh\tfg-lab" tfgadmin@172.28.60.10
```

Des d’un amfitrió amb una terminal compatible amb Bash, adapta la ruta de la clau:

```bash
ssh -i ~/.ssh/tfg-lab tfgadmin@172.28.60.10
```

Dins d’Ubuntu, comprova la versió de l’SDK i compila la solució. La restauració utilitza el proxy NuGet de Nexus.

```bash
dotnet --info
dotnet restore Tfg.Banking.slnx --configfile NuGet.Config
dotnet build Tfg.Banking.slnx --no-restore
```

## Estat de la VM, Nexus i l’agent

```bash
systemctl is-active ssh docker k3s
systemctl is-enabled docker
sudo docker compose -f infra/nexus/compose.yaml ps -a
sudo docker compose -f infra/nexus/compose.yaml logs --tail=80 nexus
sudo docker compose --env-file infra/agent/.env -f infra/agent/compose.yaml ps -a
sudo docker compose --env-file infra/agent/.env -f infra/agent/compose.yaml logs --tail=60 agent
```

Comprova si l’agent mostra `Listening for Jobs`. Si falla una descàrrega, consulta també els connectors de Nexus. El repte HTTP 401 amb una capçalera `WWW-Authenticate: Bearer` indica que el connector respon.

```bash
curl -fsS http://172.28.60.10:8081/service/rest/v1/status
curl -i http://172.28.60.10:8082/v2/
curl -i http://172.28.60.10:8083/v2/
curl -fsS http://172.28.60.10:8081/repository/nuget.org-proxy/index.json
```

Amb els fitxers locals i les credencials preparats, aquestes comandes inicien els serveis o apliquen canvis a Compose. Fes-ho amb les pipelines aturades:

```bash
sudo docker compose -f infra/nexus/compose.yaml config --quiet
sudo docker compose -f infra/nexus/compose.yaml up -d nexus
sudo docker compose --env-file infra/agent/.env -f infra/agent/compose.yaml config --quiet
sudo docker compose --env-file infra/agent/.env -f infra/agent/compose.yaml up -d --build agent
```

## K3s i dependències

```bash
sudo k3s kubectl get nodes -o wide
sudo k3s kubectl get storageclass local-path
sudo k3s kubectl get pods,svc,pvc -A
sudo k3s kubectl get pods,svc -A -o wide
sudo k3s kubectl get events -n tfg-data --sort-by=.lastTimestamp
sudo k3s kubectl describe pod sqlserver-0 -n tfg-data
sudo k3s kubectl top nodes
sudo k3s kubectl top pods -n tfg-app
```

Per comprovar SQL Server, Redis i RabbitMQ:

```bash
sudo k3s kubectl rollout status statefulset/sqlserver -n tfg-data --timeout=300s
sudo k3s kubectl -n tfg-data exec deployment/redis -- redis-cli -e PING
sudo k3s kubectl -n tfg-data exec rabbitmq-0 -- rabbitmq-diagnostics -q check_running
```

Per obrir un túnel SQL de diagnòstic limitat a la VM, mantén aquesta comanda en una terminal. El client SQL de la VM es connecta a `127.0.0.1,14330`.

```bash
sudo k3s kubectl port-forward -n tfg-data service/sqlserver 14330:1433 --address 127.0.0.1
```

## KrakenD, API activa i candidata

```bash
curl -i http://172.28.60.10:30080/__health
curl -i http://172.28.60.10:30080/version
curl -i http://172.28.60.10:30080/health/ready
curl -i http://172.28.60.10:30080/api/products
curl -i http://172.28.60.10:30081/version
curl -i http://172.28.60.10:30081/health/dependencies
```

Les peticions al port `30080` passen per KrakenD. El port `30081` apunta a `api-preview` i només respon quan el color seleccionat té endpoints preparats. Per veure selectors, rèpliques i destinataris del servei actiu:

```bash
sudo k3s kubectl get deployments -n tfg-app
sudo k3s kubectl get service api-active api-preview -n tfg-app -o custom-columns='SERVEI:.metadata.name,COLOR:.spec.selector.color'
sudo k3s kubectl get endpointslices -n tfg-app -l kubernetes.io/service-name=api-active -o wide
sudo k3s kubectl get service api-active -n tfg-app -o json |
  jq '.metadata.annotations["tfg/activation"] | if . then fromjson else null end'
```

Si necessites consultar directament un pod de preview amb l’API en execució i el Service sense endpoints, obtén primer el nom del pod amb `sudo k3s kubectl get pods -n tfg-app -l app=banking-api --show-labels`. Substitueix `NOM_DEL_POD` pel nom del pod del color de preview i mantén la connexió oberta mentre fas la consulta:

```bash
sudo k3s kubectl port-forward -n tfg-app pod/NOM_DEL_POD 18080:8080 --address 127.0.0.1
```

En una altra terminal d’Ubuntu, prova `curl -i http://127.0.0.1:18080/health/dependencies`. Les peticions de negoci també es poden executar des de [Banking.Api.http](../src/Banking.Api/Banking.Api.http).

## Observabilitat i rellotge

```bash
sudo k3s kubectl get pods,svc,pvc -n tfg-observability
curl -i http://172.28.60.10:30561/api/status
sudo k3s kubectl logs -n tfg-observability daemonset/elastic-agent --tail=100
timedatectl status
chronyc tracking
chronyc sources -n
```

Si es confirma un desfasament real amb les fonts NTP concordants, `sudo chronyc makestep` corregeix el rellotge de cop. Executa’l fora d’una prova temporal, comprova el resultat amb `chronyc tracking` i genera una petició nova per localitzar-la a Kibana.

## Operacions a Azure DevOps

Crea les pipelines a partir dels fitxers YAML. Segueix la [configuració de l’agent i d’Azure DevOps](preparacio-laboratori.md#3-registre-de-lagent-i-configuració-dazure-devops) per autoritzar l’agent, l’Environment i els grups de variables. Les pipelines de retorn i escalat utilitzen el mateix pool i l’Environment `tfg-api-lab`.

| Pipeline | Ús |
| --- | --- |
| [Entorn](../azure-pipelines-entorn.yml) | Valida el checkout, les eines i els permisos de l’agent a K3s. |
| [Components](../azure-pipelines-components.yml) | Aplica els components de suport que es seleccionin a Azure DevOps. |
| [Desplegament de l’API](../azure-pipelines-api.yml) | Prepara la candidata i demana aprovació. `versionNexus=none` construeix una versió nova. Una etiqueta existent a Nexus permet desplegar la imatge desada. |
| [Retorn de l’API](../azure-pipelines-api-rollback.yml) | Recupera el color anterior si la versió segueix disponible i compleix les comprovacions de la pipeline. |
| [Escalat de l’API](../azure-pipelines-api-scale.yml) | Aplica al color actiu el recompte declarat a [active-replicas.json](../infra/k8s/api/active-replicas.json). |

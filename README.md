# Laboratori GNU/Linux del TFG

Prototip acadèmic d’un catàleg bancari fictici. L’API i els components s’executen sobre K3s. Nexus i l’agent d’Azure DevOps s’executen amb Docker Compose.

El prototip utilitza una API .NET per validar el desplegament i l’operació d’una aplicació en una plataforma GNU/Linux. Les pipelines d’Azure DevOps automatitzen el desplegament Blue/Green a K3s, el retorn a la versió anterior i l’escalat de l’API. El laboratori també permet consultar els registres i les mètriques de l’API a Kibana.

La restauració de paquets requereix accés al servidor Nexus del laboratori configurat a `NuGet.Config`.

- [Preparació i posada en marxa del laboratori](docs/preparacio-laboratori.md)
- [Comandes habituals del laboratori](docs/comandes-laboratori.md)

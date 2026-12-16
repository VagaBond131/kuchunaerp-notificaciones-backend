# KuchunaERP · API de notificaciones

Código de `Macro.WebApi`, el proyecto ASP.NET Core que ejecuta los procesos de notificación de KuchunaERP. El canal push usa Firebase Cloud Messaging y el canal de correo usa SMTP.


| Archivo | Responsabilidad |
| --- | --- |
| [Program.cs](Macro.WebApi/Program.cs) | Registra los dos servicios en segundo plano en la API. |
| [EmailWorker.cs](Macro.WebApi/Notificaciones/EmailWorker.cs) | Procesa la cola de correo y gestiona los reintentos. |
| [NpgsqlCorreoRepositorio.cs](Macro.WebApi/Notificaciones/NpgsqlCorreoRepositorio.cs) | Lee la cola de PostgreSQL y actualiza el estado del envío. |
| [EmailTemplate.cs](Macro.WebApi/Notificaciones/EmailTemplate.cs) | Construye el mensaje en texto plano y HTML. |
| [SmtpEmailSender.cs](Macro.WebApi/Notificaciones/SmtpEmailSender.cs) | Entrega los mensajes al servidor SMTP. |
| [NotificationWorker.cs](Macro.WebApi/Notificaciones/NotificationWorker.cs) | Envía avisos push a los dispositivos registrados. |

Cuando un evento del ERP entra en la cola de notificaciones, un trigger de PostgreSQL agrega a la cola de correo las notificaciones que corresponda enviar por ese canal. El worker de correo recoge los pendientes, envía el mensaje y registra su resultado. El worker de push procesa su propia cola.

## Integración con la solución

Este proyecto forma parte de la solución KuchunaERP. Para compilarlo se necesita el SDK de .NET 10 y los proyectos `Macro.Entity`, `Macro.Repository` y `Macro.Service` junto a `Macro.WebApi`. La ejecución requiere una base de PostgreSQL con el esquema de notificaciones y la migración del canal de correo aplicada.

[appsettings.example.json](Macro.WebApi/appsettings.example.json) muestra las opciones de configuración. En la solución completa se puede copiar a `appsettings.Development.json` para uso local. Los canales vienen desactivados en el ejemplo. Las cadenas de conexión, la clave JWT y las credenciales SMTP y de Firebase se cargan mediante secretos de usuario o variables de entorno.

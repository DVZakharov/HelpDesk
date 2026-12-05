# HelpDesk.Web

Фронтенд HelpDesk: React, TypeScript, Vite. Общее описание и запуск всего окружения см. в [README в корне репозитория](../README.md).

```
npm ci
npm run dev      # запускать лучше через HelpDesk.AppHost: адреса API и Keycloak приходят оттуда
npm run build
npm run lint
```

## Типы API из OpenAPI

Спецификация API доступна в dev-режиме по адресу `/openapi/v1.json` (адрес API смотрите в панели Aspire). Сгенерировать типы:

```
npm run gen:api -- http://localhost:<порт API>/openapi/v1.json -o src/api/schema.d.ts
```

Генератор запускается через `npx` и в зависимости проекта не входит: его peer-зависимость требует TypeScript 5, а в проекте TypeScript 7.

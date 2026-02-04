---
title: EHang.LowAltitude.OpenAPI | v1
language_tabs:
  - shell: Shell
  - http: HTTP
  - javascript: JavaScript
  - ruby: Ruby
  - python: Python
  - php: PHP
  - java: Java
  - go: Go
toc_footers: []
includes: []
search: true
code_clipboard: true
highlight_theme: darkula
headingLevel: 2
generator: "@tarslib/widdershins v4.0.30"

---

# EHang.LowAltitude.OpenAPI | v1

Base URLs:

# Authentication

# Airline

## POST /api/Airline/sync

POST /api/Airline/sync

> Body 请求参数

```json
{
  "appID": "string",
  "timestamp": 0,
  "data": {
    "lastModifiedTime": null,
    "code": null,
    "startIndex": 0,
    "pageSize": 0
  }
}
```

### 请求参数

|名称|位置|类型|必选|说明|
|---|---|---|---|---|
|body|body|[OpenAPIRequestOfSyncRequestData](#schemaopenapirequestofsyncrequestdata)| 是 |none|

> 返回示例

> 200 Response

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "list": [
      {
        "code": "string",
        "createTime": 0,
        "lastModifiedTime": 0,
        "isDeleted": true,
        "orgCode": null,
        "airlineNo": null,
        "name": "string",
        "version": 0,
        "isActive": true,
        "takeoffApron": {
          "code": "string",
          "apronNo": "string",
          "name": "string",
          "location": {}
        },
        "landApron": {
          "code": "string",
          "apronNo": "string",
          "name": "string",
          "location": {}
        },
        "suitModels": null,
        "backupLandPoints": null,
        "waypoints": null,
        "envelopeBoundary": {
          "up": 0.1,
          "down": 0.1,
          "left": 0.1,
          "right": 0.1,
          "safeRadius": 0.1
        },
        "isEnabled": true,
        "auditStatus": 0,
        "remarks": null
      }
    ],
    "total": 0
  }
}
```

```
{"code":0,"msg":"string","timestamp":0,"data":{"list":[{"code":"string","createTime":0,"lastModifiedTime":0,"isDeleted":true,"orgCode":null,"airlineNo":null,"name":"string","version":0,"isActive":true,"takeoffApron":{"code":"string","apronNo":"string","name":"string","location":{}},"landApron":{"code":"string","apronNo":"string","name":"string","location":{}},"suitModels":null,"backupLandPoints":null,"waypoints":null,"envelopeBoundary":{"up":0.1,"down":0.1,"left":0.1,"right":0.1,"safeRadius":0.1},"isEnabled":true,"auditStatus":0,"remarks":null}],"total":0}}
```

### 返回结果

|状态码|状态码含义|说明|数据模型|
|---|---|---|---|
|200|[OK](https://tools.ietf.org/html/rfc7231#section-6.3.1)|OK|[OpenAPIResponseOfListResponseDataOfAirlineSyncResponseData](#schemaopenapiresponseoflistresponsedataofairlinesyncresponsedata)|

# Apron

## POST /api/Apron/sync

POST /api/Apron/sync

> Body 请求参数

```json
{
  "appID": "string",
  "timestamp": 0,
  "data": {
    "lastModifiedTime": null,
    "code": null,
    "startIndex": 0,
    "pageSize": 0
  }
}
```

### 请求参数

|名称|位置|类型|必选|说明|
|---|---|---|---|---|
|body|body|[OpenAPIRequestOfSyncRequestData](#schemaopenapirequestofsyncrequestdata)| 是 |none|

> 返回示例

> 200 Response

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "list": [
      {
        "code": "string",
        "createTime": 0,
        "lastModifiedTime": 0,
        "isDeleted": true,
        "apronNo": "string",
        "version": 0,
        "orgCode": "string",
        "name": "string",
        "location": {
          "latitude": 0.1,
          "longitude": 0.1,
          "altitude": 0.1
        },
        "shape": 0,
        "size": 0.1,
        "sizeType": 0,
        "enterTimes": 0,
        "leaveTimes": 0,
        "isEnabled": true,
        "isActive": true,
        "auditStatus": 0
      }
    ],
    "total": 0
  }
}
```

```
{"code":0,"msg":"string","timestamp":0,"data":{"list":[{"code":"string","createTime":0,"lastModifiedTime":0,"isDeleted":true,"apronNo":"string","version":0,"orgCode":"string","name":"string","location":{"latitude":0.1,"longitude":0.1,"altitude":0.1},"shape":0,"size":0.1,"sizeType":0,"enterTimes":0,"leaveTimes":0,"isEnabled":true,"isActive":true,"auditStatus":0}],"total":0}}
```

### 返回结果

|状态码|状态码含义|说明|数据模型|
|---|---|---|---|
|200|[OK](https://tools.ietf.org/html/rfc7231#section-6.3.1)|OK|[OpenAPIResponseOfListResponseDataOfApronSyncResponseData](#schemaopenapiresponseoflistresponsedataofapronsyncresponsedata)|

# FlightPlan

## POST /api/FlightPlan/submit

POST /api/FlightPlan/submit

> Body 请求参数

```yaml
type: object
properties:
  files:
    $ref: "#/components/schemas/IFormFile"
    example: ""
  jsonData:
    type: string
    example: ""

```

### 请求参数

|名称|位置|类型|必选|说明|
|---|---|---|---|---|
|body|body|object| 是 |none|
|» files|body|[IFormFile](#schemaiformfile)| 否 |none|
|» jsonData|body|string| 否 |none|

> 返回示例

> 200 Response

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "code": null,
    "planNo": null,
    "auditMode": 0,
    "auditStatus": 0,
    "regulationLevel": 0,
    "needsRelease": true
  }
}
```

```
{"code":0,"msg":"string","timestamp":0,"data":{"code":null,"planNo":null,"auditMode":0,"auditStatus":0,"regulationLevel":0,"needsRelease":true}}
```

### 返回结果

|状态码|状态码含义|说明|数据模型|
|---|---|---|---|
|200|[OK](https://tools.ietf.org/html/rfc7231#section-6.3.1)|OK|[OpenAPIResponseOfFlightPlanSubmitResponseData](#schemaopenapiresponseofflightplansubmitresponsedata)|

## POST /api/FlightPlan/sync

POST /api/FlightPlan/sync

> Body 请求参数

```json
{
  "appID": "string",
  "timestamp": 0,
  "data": {
    "startIndex": 0,
    "pageSize": 0,
    "lastModifiedTime": null,
    "code": null
  }
}
```

### 请求参数

|名称|位置|类型|必选|说明|
|---|---|---|---|---|
|body|body|[OpenAPIRequestOfFlightPlanSyncRequestData](#schemaopenapirequestofflightplansyncrequestdata)| 是 |none|

> 返回示例

> 200 Response

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "list": [
      {
        "code": null,
        "planNo": null,
        "operationType": 0,
        "priority": 0,
        "flightMode": 0,
        "uavModel": null,
        "uasIds": [
          "string"
        ],
        "estimatedStartTime": 0,
        "estimatedEndTime": 0,
        "airlineCode": null,
        "flightFence": {
          "minAltitude": 0.1,
          "maxAltitude": 0.1,
          "coordinates": [
            null
          ]
        },
        "emergencyProcedureAttachment": {
          "path": "string",
          "uploadTime": 0,
          "size": 0
        },
        "memo": null,
        "flightAddresses": [
          "string"
        ],
        "auditMode": 0,
        "auditStatus": 0,
        "auditTime": null,
        "auditReply": null,
        "executionStatus": 0,
        "createTime": 0,
        "lastModifiedTime": 0,
        "requiresSpecialProtection": null,
        "needsPriorityAttention": null
      }
    ],
    "total": 0
  }
}
```

```
{"code":0,"msg":"string","timestamp":0,"data":{"list":[{"code":null,"planNo":null,"operationType":0,"priority":0,"flightMode":0,"uavModel":null,"uasIds":["string"],"estimatedStartTime":0,"estimatedEndTime":0,"airlineCode":null,"flightFence":{"minAltitude":0.1,"maxAltitude":0.1,"coordinates":[null]},"emergencyProcedureAttachment":{"path":"string","uploadTime":0,"size":0},"memo":null,"flightAddresses":["string"],"auditMode":0,"auditStatus":0,"auditTime":null,"auditReply":null,"executionStatus":0,"createTime":0,"lastModifiedTime":0,"requiresSpecialProtection":null,"needsPriorityAttention":null}],"total":0}}
```

### 返回结果

|状态码|状态码含义|说明|数据模型|
|---|---|---|---|
|200|[OK](https://tools.ietf.org/html/rfc7231#section-6.3.1)|OK|[OpenAPIResponseOfListResponseDataOfFlightPlanSyncResponseItem](#schemaopenapiresponseoflistresponsedataofflightplansyncresponseitem)|

# 数据模型

<h2 id="tocS_AirlineSuitModel">AirlineSuitModel</h2>

<a id="schemaairlinesuitmodel"></a>
<a id="schema_AirlineSuitModel"></a>
<a id="tocSairlinesuitmodel"></a>
<a id="tocsairlinesuitmodel"></a>

```json
{
  "estimatedDuration": 0,
  "name": "string",
  "maxSpeed": 0.1
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|estimatedDuration|integer(int32)|false|none||none|
|name|string|false|none||none|
|maxSpeed|number(float)|false|none||none|

<h2 id="tocS_AirlineSyncResponseData">AirlineSyncResponseData</h2>

<a id="schemaairlinesyncresponsedata"></a>
<a id="schema_AirlineSyncResponseData"></a>
<a id="tocSairlinesyncresponsedata"></a>
<a id="tocsairlinesyncresponsedata"></a>

```json
{
  "code": "string",
  "createTime": 0,
  "lastModifiedTime": 0,
  "isDeleted": true,
  "orgCode": null,
  "airlineNo": null,
  "name": "string",
  "version": 0,
  "isActive": true,
  "takeoffApron": {
    "code": "string",
    "apronNo": "string",
    "name": "string",
    "location": {
      "latitude": 0.1,
      "longitude": 0.1,
      "altitude": 0.1
    }
  },
  "landApron": {
    "code": "string",
    "apronNo": "string",
    "name": "string",
    "location": {
      "latitude": 0.1,
      "longitude": 0.1,
      "altitude": 0.1
    }
  },
  "suitModels": null,
  "backupLandPoints": null,
  "waypoints": null,
  "envelopeBoundary": {
    "up": 0.1,
    "down": 0.1,
    "left": 0.1,
    "right": 0.1,
    "safeRadius": 0.1
  },
  "isEnabled": true,
  "auditStatus": 0,
  "remarks": null
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|string|false|none||none|
|createTime|integer(int64)|false|none||none|
|lastModifiedTime|integer(int64)|false|none||none|
|isDeleted|boolean|false|none||none|
|orgCode|null¦null|false|none||none|
|airlineNo|null¦null|false|none||none|
|name|string|true|none||none|
|version|integer(int32)|false|none||none|
|isActive|boolean|false|none||none|
|takeoffApron|[ApronDto](#schemaaprondto)|false|none||none|
|landApron|[ApronDto](#schemaaprondto)|false|none||none|
|suitModels|null¦null|false|none||none|
|backupLandPoints|null¦null|false|none||none|
|waypoints|null¦null|false|none||none|
|envelopeBoundary|[EnvelopeBoundary](#schemaenvelopeboundary)|false|none||none|
|isEnabled|boolean|false|none||none|
|auditStatus|[AuditStatus](#schemaauditstatus)|false|none||none|
|remarks|null¦null|false|none||none|

<h2 id="tocS_ApronDto">ApronDto</h2>

<a id="schemaaprondto"></a>
<a id="schema_ApronDto"></a>
<a id="tocSaprondto"></a>
<a id="tocsaprondto"></a>

```json
{
  "code": "string",
  "apronNo": "string",
  "name": "string",
  "location": {
    "latitude": 0.1,
    "longitude": 0.1,
    "altitude": 0.1
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|string|false|none||none|
|apronNo|string|false|none||none|
|name|string|false|none||none|
|location|[Location](#schemalocation)|false|none||none|

<h2 id="tocS_ApronSyncResponseData">ApronSyncResponseData</h2>

<a id="schemaapronsyncresponsedata"></a>
<a id="schema_ApronSyncResponseData"></a>
<a id="tocSapronsyncresponsedata"></a>
<a id="tocsapronsyncresponsedata"></a>

```json
{
  "code": "string",
  "createTime": 0,
  "lastModifiedTime": 0,
  "isDeleted": true,
  "apronNo": "string",
  "version": 0,
  "orgCode": "string",
  "name": "string",
  "location": {
    "latitude": 0.1,
    "longitude": 0.1,
    "altitude": 0.1
  },
  "shape": 0,
  "size": 0.1,
  "sizeType": 0,
  "enterTimes": 0,
  "leaveTimes": 0,
  "isEnabled": true,
  "isActive": true,
  "auditStatus": 0
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|string|false|none||none|
|createTime|integer(int64)|false|none||none|
|lastModifiedTime|integer(int64)|false|none||none|
|isDeleted|boolean|false|none||none|
|apronNo|string|false|none||none|
|version|integer(int32)|false|none||none|
|orgCode|string|false|none||none|
|name|string|false|none||none|
|location|[Location](#schemalocation)|false|none||none|
|shape|[Shape](#schemashape)|false|none||none|
|size|number(float)|false|none||none|
|sizeType|[SizeType](#schemasizetype)|false|none||none|
|enterTimes|integer(int32)|false|none||none|
|leaveTimes|integer(int32)|false|none||none|
|isEnabled|boolean|false|none||none|
|isActive|boolean|false|none||none|
|auditStatus|[AuditStatus](#schemaauditstatus)|false|none||none|

<h2 id="tocS_Attachment">Attachment</h2>

<a id="schemaattachment"></a>
<a id="schema_Attachment"></a>
<a id="tocSattachment"></a>
<a id="tocsattachment"></a>

```json
{
  "path": "string",
  "uploadTime": 0,
  "size": 0
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|path|string|false|none||none|
|uploadTime|integer(int64)|false|none||none|
|size|integer(int64)|false|none||none|

<h2 id="tocS_AuditMode">AuditMode</h2>

<a id="schemaauditmode"></a>
<a id="schema_AuditMode"></a>
<a id="tocSauditmode"></a>
<a id="tocsauditmode"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_AuditStatus">AuditStatus</h2>

<a id="schemaauditstatus"></a>
<a id="schema_AuditStatus"></a>
<a id="tocSauditstatus"></a>
<a id="tocsauditstatus"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_EnvelopeBoundary">EnvelopeBoundary</h2>

<a id="schemaenvelopeboundary"></a>
<a id="schema_EnvelopeBoundary"></a>
<a id="tocSenvelopeboundary"></a>
<a id="tocsenvelopeboundary"></a>

```json
{
  "up": 0.1,
  "down": 0.1,
  "left": 0.1,
  "right": 0.1,
  "safeRadius": 0.1
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|up|number(float)|false|none||none|
|down|number(float)|false|none||none|
|left|number(float)|false|none||none|
|right|number(float)|false|none||none|
|safeRadius|number(double)|false|none||none|

<h2 id="tocS_FlightFence">FlightFence</h2>

<a id="schemaflightfence"></a>
<a id="schema_FlightFence"></a>
<a id="tocSflightfence"></a>
<a id="tocsflightfence"></a>

```json
{
  "minAltitude": 0.1,
  "maxAltitude": 0.1,
  "coordinates": [
    {
      "latitude": 0.1,
      "longitude": 0.1
    }
  ]
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|minAltitude|number(double)|false|none||none|
|maxAltitude|number(double)|false|none||none|
|coordinates|[[Location2D](#schemalocation2d)]|false|none||none|

<h2 id="tocS_FlightMode">FlightMode</h2>

<a id="schemaflightmode"></a>
<a id="schema_FlightMode"></a>
<a id="tocSflightmode"></a>
<a id="tocsflightmode"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_FlightPlanSubmitResponseData">FlightPlanSubmitResponseData</h2>

<a id="schemaflightplansubmitresponsedata"></a>
<a id="schema_FlightPlanSubmitResponseData"></a>
<a id="tocSflightplansubmitresponsedata"></a>
<a id="tocsflightplansubmitresponsedata"></a>

```json
{
  "code": null,
  "planNo": null,
  "auditMode": 0,
  "auditStatus": 0,
  "regulationLevel": 0,
  "needsRelease": true
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|null¦null|false|none||none|
|planNo|null¦null|false|none||none|
|auditMode|[AuditMode](#schemaauditmode)|false|none||none|
|auditStatus|[AuditStatus](#schemaauditstatus)|false|none||none|
|regulationLevel|[FlightRegulationLevel](#schemaflightregulationlevel)|false|none||none|
|needsRelease|boolean|false|none||none|

<h2 id="tocS_FlightPlanSyncRequestData">FlightPlanSyncRequestData</h2>

<a id="schemaflightplansyncrequestdata"></a>
<a id="schema_FlightPlanSyncRequestData"></a>
<a id="tocSflightplansyncrequestdata"></a>
<a id="tocsflightplansyncrequestdata"></a>

```json
{
  "startIndex": 0,
  "pageSize": 0,
  "lastModifiedTime": null,
  "code": null
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|startIndex|integer(int32)|false|none||none|
|pageSize|integer(int32)|false|none||none|
|lastModifiedTime|null(int64)¦null|false|none||none|
|code|null¦null|false|none||none|

<h2 id="tocS_FlightPlanSyncResponseItem">FlightPlanSyncResponseItem</h2>

<a id="schemaflightplansyncresponseitem"></a>
<a id="schema_FlightPlanSyncResponseItem"></a>
<a id="tocSflightplansyncresponseitem"></a>
<a id="tocsflightplansyncresponseitem"></a>

```json
{
  "code": null,
  "planNo": null,
  "operationType": 0,
  "priority": 0,
  "flightMode": 0,
  "uavModel": null,
  "uasIds": [
    "string"
  ],
  "estimatedStartTime": 0,
  "estimatedEndTime": 0,
  "airlineCode": null,
  "flightFence": {
    "minAltitude": 0.1,
    "maxAltitude": 0.1,
    "coordinates": [
      {
        "latitude": 0.1,
        "longitude": 0.1
      }
    ]
  },
  "emergencyProcedureAttachment": {
    "path": "string",
    "uploadTime": 0,
    "size": 0
  },
  "memo": null,
  "flightAddresses": [
    "string"
  ],
  "auditMode": 0,
  "auditStatus": 0,
  "auditTime": null,
  "auditReply": null,
  "executionStatus": 0,
  "createTime": 0,
  "lastModifiedTime": 0,
  "requiresSpecialProtection": null,
  "needsPriorityAttention": null
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|null¦null|false|none||none|
|planNo|null¦null|false|none||none|
|operationType|[OperationType](#schemaoperationtype)|false|none||none|
|priority|[Priority](#schemapriority)|false|none||none|
|flightMode|[FlightMode](#schemaflightmode)|false|none||none|
|uavModel|null¦null|false|none||none|
|uasIds|[string]|false|none||none|
|estimatedStartTime|integer(int64)|false|none||none|
|estimatedEndTime|integer(int64)|false|none||none|
|airlineCode|null¦null|false|none||none|
|flightFence|[FlightFence](#schemaflightfence)|false|none||none|
|emergencyProcedureAttachment|[Attachment](#schemaattachment)|false|none||none|
|memo|null¦null|false|none||none|
|flightAddresses|[string]|false|none||none|
|auditMode|[AuditMode](#schemaauditmode)|false|none||none|
|auditStatus|[AuditStatus](#schemaauditstatus)|false|none||none|
|auditTime|null(int64)¦null|false|none||none|
|auditReply|null¦null|false|none||none|
|executionStatus|[FlightStatus](#schemaflightstatus)|false|none||none|
|createTime|integer(int64)|false|none||none|
|lastModifiedTime|integer(int64)|false|none||none|
|requiresSpecialProtection|null¦null|false|none||none|
|needsPriorityAttention|null¦null|false|none||none|

<h2 id="tocS_FlightRegulationLevel">FlightRegulationLevel</h2>

<a id="schemaflightregulationlevel"></a>
<a id="schema_FlightRegulationLevel"></a>
<a id="tocSflightregulationlevel"></a>
<a id="tocsflightregulationlevel"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_FlightStatus">FlightStatus</h2>

<a id="schemaflightstatus"></a>
<a id="schema_FlightStatus"></a>
<a id="tocSflightstatus"></a>
<a id="tocsflightstatus"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_ListResponseDataOfAirlineSyncResponseData">ListResponseDataOfAirlineSyncResponseData</h2>

<a id="schemalistresponsedataofairlinesyncresponsedata"></a>
<a id="schema_ListResponseDataOfAirlineSyncResponseData"></a>
<a id="tocSlistresponsedataofairlinesyncresponsedata"></a>
<a id="tocslistresponsedataofairlinesyncresponsedata"></a>

```json
{
  "list": [
    {
      "code": "string",
      "createTime": 0,
      "lastModifiedTime": 0,
      "isDeleted": true,
      "orgCode": null,
      "airlineNo": null,
      "name": "string",
      "version": 0,
      "isActive": true,
      "takeoffApron": {
        "code": "string",
        "apronNo": "string",
        "name": "string",
        "location": {
          "latitude": 0.1,
          "longitude": 0.1,
          "altitude": 0.1
        }
      },
      "landApron": {
        "code": "string",
        "apronNo": "string",
        "name": "string",
        "location": {
          "latitude": 0.1,
          "longitude": 0.1,
          "altitude": 0.1
        }
      },
      "suitModels": null,
      "backupLandPoints": null,
      "waypoints": null,
      "envelopeBoundary": {
        "up": 0.1,
        "down": 0.1,
        "left": 0.1,
        "right": 0.1,
        "safeRadius": 0.1
      },
      "isEnabled": true,
      "auditStatus": 0,
      "remarks": null
    }
  ],
  "total": 0
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|list|[[AirlineSyncResponseData](#schemaairlinesyncresponsedata)]|false|none||none|
|total|integer(int32)|false|none||none|

<h2 id="tocS_ListResponseDataOfApronSyncResponseData">ListResponseDataOfApronSyncResponseData</h2>

<a id="schemalistresponsedataofapronsyncresponsedata"></a>
<a id="schema_ListResponseDataOfApronSyncResponseData"></a>
<a id="tocSlistresponsedataofapronsyncresponsedata"></a>
<a id="tocslistresponsedataofapronsyncresponsedata"></a>

```json
{
  "list": [
    {
      "code": "string",
      "createTime": 0,
      "lastModifiedTime": 0,
      "isDeleted": true,
      "apronNo": "string",
      "version": 0,
      "orgCode": "string",
      "name": "string",
      "location": {
        "latitude": 0.1,
        "longitude": 0.1,
        "altitude": 0.1
      },
      "shape": 0,
      "size": 0.1,
      "sizeType": 0,
      "enterTimes": 0,
      "leaveTimes": 0,
      "isEnabled": true,
      "isActive": true,
      "auditStatus": 0
    }
  ],
  "total": 0
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|list|[[ApronSyncResponseData](#schemaapronsyncresponsedata)]|false|none||none|
|total|integer(int32)|false|none||none|

<h2 id="tocS_ListResponseDataOfFlightPlanSyncResponseItem">ListResponseDataOfFlightPlanSyncResponseItem</h2>

<a id="schemalistresponsedataofflightplansyncresponseitem"></a>
<a id="schema_ListResponseDataOfFlightPlanSyncResponseItem"></a>
<a id="tocSlistresponsedataofflightplansyncresponseitem"></a>
<a id="tocslistresponsedataofflightplansyncresponseitem"></a>

```json
{
  "list": [
    {
      "code": null,
      "planNo": null,
      "operationType": 0,
      "priority": 0,
      "flightMode": 0,
      "uavModel": null,
      "uasIds": [
        "string"
      ],
      "estimatedStartTime": 0,
      "estimatedEndTime": 0,
      "airlineCode": null,
      "flightFence": {
        "minAltitude": 0.1,
        "maxAltitude": 0.1,
        "coordinates": [
          {
            "latitude": null,
            "longitude": null
          }
        ]
      },
      "emergencyProcedureAttachment": {
        "path": "string",
        "uploadTime": 0,
        "size": 0
      },
      "memo": null,
      "flightAddresses": [
        "string"
      ],
      "auditMode": 0,
      "auditStatus": 0,
      "auditTime": null,
      "auditReply": null,
      "executionStatus": 0,
      "createTime": 0,
      "lastModifiedTime": 0,
      "requiresSpecialProtection": null,
      "needsPriorityAttention": null
    }
  ],
  "total": 0
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|list|[[FlightPlanSyncResponseItem](#schemaflightplansyncresponseitem)]|false|none||none|
|total|integer(int32)|false|none||none|

<h2 id="tocS_Location">Location</h2>

<a id="schemalocation"></a>
<a id="schema_Location"></a>
<a id="tocSlocation"></a>
<a id="tocslocation"></a>

```json
{
  "latitude": 0.1,
  "longitude": 0.1,
  "altitude": 0.1
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|latitude|number(double)|false|none||none|
|longitude|number(double)|false|none||none|
|altitude|number(double)|false|none||none|

<h2 id="tocS_Location2D">Location2D</h2>

<a id="schemalocation2d"></a>
<a id="schema_Location2D"></a>
<a id="tocSlocation2d"></a>
<a id="tocslocation2d"></a>

```json
{
  "latitude": 0.1,
  "longitude": 0.1
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|latitude|number(double)|false|none||none|
|longitude|number(double)|false|none||none|

<h2 id="tocS_OpenAPIRequestOfFlightPlanSyncRequestData">OpenAPIRequestOfFlightPlanSyncRequestData</h2>

<a id="schemaopenapirequestofflightplansyncrequestdata"></a>
<a id="schema_OpenAPIRequestOfFlightPlanSyncRequestData"></a>
<a id="tocSopenapirequestofflightplansyncrequestdata"></a>
<a id="tocsopenapirequestofflightplansyncrequestdata"></a>

```json
{
  "appID": "string",
  "timestamp": 0,
  "data": {
    "startIndex": 0,
    "pageSize": 0,
    "lastModifiedTime": null,
    "code": null
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|appID|string|true|none||none|
|timestamp|integer(int64)|true|none||none|
|data|[FlightPlanSyncRequestData](#schemaflightplansyncrequestdata)|false|none||none|

<h2 id="tocS_OpenAPIRequestOfSyncRequestData">OpenAPIRequestOfSyncRequestData</h2>

<a id="schemaopenapirequestofsyncrequestdata"></a>
<a id="schema_OpenAPIRequestOfSyncRequestData"></a>
<a id="tocSopenapirequestofsyncrequestdata"></a>
<a id="tocsopenapirequestofsyncrequestdata"></a>

```json
{
  "appID": "string",
  "timestamp": 0,
  "data": {
    "lastModifiedTime": null,
    "code": null,
    "startIndex": 0,
    "pageSize": 0
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|appID|string|true|none||none|
|timestamp|integer(int64)|true|none||none|
|data|[SyncRequestData](#schemasyncrequestdata)|false|none||none|

<h2 id="tocS_OpenAPIResponseOfFlightPlanSubmitResponseData">OpenAPIResponseOfFlightPlanSubmitResponseData</h2>

<a id="schemaopenapiresponseofflightplansubmitresponsedata"></a>
<a id="schema_OpenAPIResponseOfFlightPlanSubmitResponseData"></a>
<a id="tocSopenapiresponseofflightplansubmitresponsedata"></a>
<a id="tocsopenapiresponseofflightplansubmitresponsedata"></a>

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "code": null,
    "planNo": null,
    "auditMode": 0,
    "auditStatus": 0,
    "regulationLevel": 0,
    "needsRelease": true
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|integer(int32)|false|none||none|
|msg|string|true|none||none|
|timestamp|integer(int64)|false|none||none|
|data|[FlightPlanSubmitResponseData](#schemaflightplansubmitresponsedata)|false|none||none|

<h2 id="tocS_OpenAPIResponseOfListResponseDataOfAirlineSyncResponseData">OpenAPIResponseOfListResponseDataOfAirlineSyncResponseData</h2>

<a id="schemaopenapiresponseoflistresponsedataofairlinesyncresponsedata"></a>
<a id="schema_OpenAPIResponseOfListResponseDataOfAirlineSyncResponseData"></a>
<a id="tocSopenapiresponseoflistresponsedataofairlinesyncresponsedata"></a>
<a id="tocsopenapiresponseoflistresponsedataofairlinesyncresponsedata"></a>

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "list": [
      {
        "code": "string",
        "createTime": 0,
        "lastModifiedTime": 0,
        "isDeleted": true,
        "orgCode": null,
        "airlineNo": null,
        "name": "string",
        "version": 0,
        "isActive": true,
        "takeoffApron": {
          "code": "string",
          "apronNo": "string",
          "name": "string",
          "location": {}
        },
        "landApron": {
          "code": "string",
          "apronNo": "string",
          "name": "string",
          "location": {}
        },
        "suitModels": null,
        "backupLandPoints": null,
        "waypoints": null,
        "envelopeBoundary": {
          "up": 0.1,
          "down": 0.1,
          "left": 0.1,
          "right": 0.1,
          "safeRadius": 0.1
        },
        "isEnabled": true,
        "auditStatus": 0,
        "remarks": null
      }
    ],
    "total": 0
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|integer(int32)|false|none||none|
|msg|string|true|none||none|
|timestamp|integer(int64)|false|none||none|
|data|[ListResponseDataOfAirlineSyncResponseData](#schemalistresponsedataofairlinesyncresponsedata)|false|none||none|

<h2 id="tocS_OpenAPIResponseOfListResponseDataOfApronSyncResponseData">OpenAPIResponseOfListResponseDataOfApronSyncResponseData</h2>

<a id="schemaopenapiresponseoflistresponsedataofapronsyncresponsedata"></a>
<a id="schema_OpenAPIResponseOfListResponseDataOfApronSyncResponseData"></a>
<a id="tocSopenapiresponseoflistresponsedataofapronsyncresponsedata"></a>
<a id="tocsopenapiresponseoflistresponsedataofapronsyncresponsedata"></a>

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "list": [
      {
        "code": "string",
        "createTime": 0,
        "lastModifiedTime": 0,
        "isDeleted": true,
        "apronNo": "string",
        "version": 0,
        "orgCode": "string",
        "name": "string",
        "location": {
          "latitude": 0.1,
          "longitude": 0.1,
          "altitude": 0.1
        },
        "shape": 0,
        "size": 0.1,
        "sizeType": 0,
        "enterTimes": 0,
        "leaveTimes": 0,
        "isEnabled": true,
        "isActive": true,
        "auditStatus": 0
      }
    ],
    "total": 0
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|integer(int32)|false|none||none|
|msg|string|true|none||none|
|timestamp|integer(int64)|false|none||none|
|data|[ListResponseDataOfApronSyncResponseData](#schemalistresponsedataofapronsyncresponsedata)|false|none||none|

<h2 id="tocS_OpenAPIResponseOfListResponseDataOfFlightPlanSyncResponseItem">OpenAPIResponseOfListResponseDataOfFlightPlanSyncResponseItem</h2>

<a id="schemaopenapiresponseoflistresponsedataofflightplansyncresponseitem"></a>
<a id="schema_OpenAPIResponseOfListResponseDataOfFlightPlanSyncResponseItem"></a>
<a id="tocSopenapiresponseoflistresponsedataofflightplansyncresponseitem"></a>
<a id="tocsopenapiresponseoflistresponsedataofflightplansyncresponseitem"></a>

```json
{
  "code": 0,
  "msg": "string",
  "timestamp": 0,
  "data": {
    "list": [
      {
        "code": null,
        "planNo": null,
        "operationType": 0,
        "priority": 0,
        "flightMode": 0,
        "uavModel": null,
        "uasIds": [
          "string"
        ],
        "estimatedStartTime": 0,
        "estimatedEndTime": 0,
        "airlineCode": null,
        "flightFence": {
          "minAltitude": 0.1,
          "maxAltitude": 0.1,
          "coordinates": [
            null
          ]
        },
        "emergencyProcedureAttachment": {
          "path": "string",
          "uploadTime": 0,
          "size": 0
        },
        "memo": null,
        "flightAddresses": [
          "string"
        ],
        "auditMode": 0,
        "auditStatus": 0,
        "auditTime": null,
        "auditReply": null,
        "executionStatus": 0,
        "createTime": 0,
        "lastModifiedTime": 0,
        "requiresSpecialProtection": null,
        "needsPriorityAttention": null
      }
    ],
    "total": 0
  }
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|code|integer(int32)|false|none||none|
|msg|string|true|none||none|
|timestamp|integer(int64)|false|none||none|
|data|[ListResponseDataOfFlightPlanSyncResponseItem](#schemalistresponsedataofflightplansyncresponseitem)|false|none||none|

<h2 id="tocS_OperationType">OperationType</h2>

<a id="schemaoperationtype"></a>
<a id="schema_OperationType"></a>
<a id="tocSoperationtype"></a>
<a id="tocsoperationtype"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_Priority">Priority</h2>

<a id="schemapriority"></a>
<a id="schema_Priority"></a>
<a id="tocSpriority"></a>
<a id="tocspriority"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_Shape">Shape</h2>

<a id="schemashape"></a>
<a id="schema_Shape"></a>
<a id="tocSshape"></a>
<a id="tocsshape"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_SizeType">SizeType</h2>

<a id="schemasizetype"></a>
<a id="schema_SizeType"></a>
<a id="tocSsizetype"></a>
<a id="tocssizetype"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|

<h2 id="tocS_SyncRequestData">SyncRequestData</h2>

<a id="schemasyncrequestdata"></a>
<a id="schema_SyncRequestData"></a>
<a id="tocSsyncrequestdata"></a>
<a id="tocssyncrequestdata"></a>

```json
{
  "lastModifiedTime": null,
  "code": null,
  "startIndex": 0,
  "pageSize": 0
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|lastModifiedTime|null(int64)¦null|false|none||none|
|code|null¦null|false|none||none|
|startIndex|integer(int32)|true|none||none|
|pageSize|integer(int32)|true|none||none|

<h2 id="tocS_WaypointLocation">WaypointLocation</h2>

<a id="schemawaypointlocation"></a>
<a id="schema_WaypointLocation"></a>
<a id="tocSwaypointlocation"></a>
<a id="tocswaypointlocation"></a>

```json
{
  "waypointType": 0,
  "stayDuration": 0,
  "latitude": 0.1,
  "longitude": 0.1,
  "altitude": 0.1
}

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|waypointType|[WaypointType](#schemawaypointtype)|false|none||none|
|stayDuration|integer(int32)|false|none||none|
|latitude|number(double)|false|none||none|
|longitude|number(double)|false|none||none|
|altitude|number(double)|false|none||none|

<h2 id="tocS_WaypointType">WaypointType</h2>

<a id="schemawaypointtype"></a>
<a id="schema_WaypointType"></a>
<a id="tocSwaypointtype"></a>
<a id="tocswaypointtype"></a>

```json
0

```

### 属性

|名称|类型|必选|约束|中文名|说明|
|---|---|---|---|---|---|
|*anonymous*|integer|false|none||none|


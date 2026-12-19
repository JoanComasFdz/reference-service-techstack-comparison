use crate::database::{get_latest_instrument_status, save_instrument_status};
use crate::models::InstrumentStatusChangedEvent;
use actix_web::{web, HttpResponse, Responder};
use sea_orm::DatabaseConnection;

/// Application state shared across handlers
pub struct AppState {
    pub db_pool: DatabaseConnection,
}

/// GET /kpi endpoint - returns the latest instrument status
pub async fn get_kpi(data: web::Data<AppState>) -> impl Responder {
    match get_latest_instrument_status(&data.db_pool).await {
        Ok(Some(status)) => HttpResponse::Ok().json(status),
        Ok(None) => HttpResponse::NotFound().json(serde_json::json!({
            "error": "No instrument status records found"
        })),
        Err(e) => {
            log::error!("Error fetching latest instrument status: {e}");
            HttpResponse::InternalServerError().json(serde_json::json!({
                "error": "Failed to fetch latest instrument status"
            }))
        }
    }
}

/// POST /instrument-status endpoint - stores one instrument.status.changed event and answers its id
pub async fn post_instrument_status(
    data: web::Data<AppState>,
    event: web::Json<InstrumentStatusChangedEvent>,
) -> impl Responder {
    let device_id = event.get_device_id();
    let previous_status = event.get_previous_status();
    let current_status = event.get_current_status();
    if device_id.is_empty() || previous_status.is_empty() || current_status.is_empty() {
        return HttpResponse::BadRequest().json(serde_json::json!({
            "error": "deviceId, previousStatus and currentStatus are required"
        }));
    }

    match save_instrument_status(&data.db_pool, device_id, previous_status, current_status).await {
        Ok(id) => HttpResponse::Created().json(serde_json::json!({ "id": id })),
        Err(e) => {
            log::error!("Error saving instrument status: {e}");
            HttpResponse::InternalServerError().json(serde_json::json!({
                "error": "Failed to save instrument status"
            }))
        }
    }
}

/// Configure API routes
pub fn configure_routes(cfg: &mut web::ServiceConfig) {
    cfg.service(web::resource("/kpi").route(web::get().to(get_kpi)));
    cfg.service(web::resource("/instrument-status").route(web::post().to(post_instrument_status)));
}

package com.joancomasfdz.performancetest;

import java.time.Instant;

/**
 * An instrument status record, as stored in the table and returned by GET /kpi.
 *
 * @param id the generated id of the record
 * @param deviceId the unique identifier of the device
 * @param previousStatus the status before the change
 * @param currentStatus the status after the change
 * @param timestamp the time when the status change was stored
 */
public record InstrumentStatus(Integer id, String deviceId, String previousStatus, String currentStatus, Instant timestamp) {
}

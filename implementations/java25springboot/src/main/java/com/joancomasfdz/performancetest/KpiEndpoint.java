package com.joancomasfdz.performancetest;

import java.util.Optional;

import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * REST controller that provides KPI endpoints for instrument status data.
 * Exposes HTTP endpoints for retrieving the latest instrument status information.
 */
@RestController
public class KpiEndpoint {

    private final InstrumentStatusRepository repository;

    /**
     * Constructs a new KpiEndpoint.
     *
     * @param repository the repository for accessing instrument status records
     */
    public KpiEndpoint(InstrumentStatusRepository repository) {
        this.repository = repository;
    }

    /**
     * Retrieves the most recent instrument status record.
     * This endpoint returns the latest status change event that was processed and stored.
     *
     * @return the latest instrument status record, or 404 Not Found if no records exist
     */
    @GetMapping("/kpi")
    public ResponseEntity<InstrumentStatus> getLatestInstrumentStatus() {
        InstrumentStatus status = repository.findFirstByOrderByTimestampDesc();
        return ResponseEntity.of(Optional.ofNullable(status));
    }
}

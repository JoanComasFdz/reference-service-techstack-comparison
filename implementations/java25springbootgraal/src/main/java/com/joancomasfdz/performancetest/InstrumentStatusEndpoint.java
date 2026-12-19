package com.joancomasfdz.performancetest;

import com.joancomasfdz.java25.events.InstrumentStatusChangedEvent;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RestController;

import java.time.Instant;

/**
 * REST endpoint for storing instrument status changes over HTTP: the write path the API load test measures.
 */
@RestController
public class InstrumentStatusEndpoint {

    private static final Logger log = LoggerFactory.getLogger(InstrumentStatusEndpoint.class);

    private final InstrumentStatusRepository repository;

    public InstrumentStatusEndpoint(InstrumentStatusRepository repository) {
        this.repository = repository;
    }

    /**
     * Stores one instrument.status.changed event and answers its id.
     *
     * @param event the instrument.status.changed CloudEvent
     * @return 201 with the stored row's id, or 400 when deviceId, previousStatus or currentStatus is missing or empty
     */
    @PostMapping("/instrument-status")
    public ResponseEntity<CreatedInstrumentStatus> store(@RequestBody InstrumentStatusChangedEvent event) {
        if (isEmpty(event.getDeviceId()) || isEmpty(event.getPreviousStatus()) || isEmpty(event.getCurrentStatus())) {
            return ResponseEntity.badRequest().build();
        }

        InstrumentStatus status = new InstrumentStatus(
                event.getDeviceId(),
                event.getPreviousStatus(),
                event.getCurrentStatus(),
                Instant.now()
        );
        repository.save(status);
        log.info("Saved instrument status to database with ID: {}", status.getId());

        return ResponseEntity.status(HttpStatus.CREATED).body(new CreatedInstrumentStatus(status.getId()));
    }

    private static boolean isEmpty(String value) {
        return value == null || value.isEmpty();
    }
}
